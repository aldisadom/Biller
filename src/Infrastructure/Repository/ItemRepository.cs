using Dapper;
using Domain.Entities;
using Domain.Repositories;
using System.Data;

namespace Infrastructure.Repository;

public class ItemRepository : IItemRepository
{
    private readonly IDbConnection _dbConnection;

    public ItemRepository(IDbConnection dbConnection)
    {
        _dbConnection = dbConnection;
    }

    public async Task<ItemEntity?> Get(Guid id, int? version)
    {
        // The item with the name and price of one version: version, or the default (items.version) when
        // version is null. Both tables have an id column, so every column is qualified.
        string sql = @"SELECT i.id, i.seller_id, i.quantity, i.customers_only, v.version, v.name, v.price
                        FROM items i
                        JOIN item_versions v ON v.item_id = i.id AND v.version = COALESCE(@Version, i.version)
                        WHERE i.id=@Id";

        ItemEntity? item = await _dbConnection.QuerySingleOrDefaultAsync<ItemEntity>(sql, new { id, version });
        if (item is null)
            return null;

        // The listed customers, each with the price it gets: its own, else the default version's
        string customersSql = @"SELECT ic.customer_id, COALESCE(own.price, def.price) AS price
                                FROM item_customers ic
                                JOIN customers c ON c.id = ic.customer_id
                                JOIN items i ON i.id = ic.item_id
                                JOIN item_versions def ON def.item_id = i.id AND def.version = i.version
                                LEFT JOIN item_versions own ON own.item_id = ic.item_id AND own.version = ic.version
                                WHERE ic.item_id=@Id
                                ORDER BY c.company_name, c.id";

        item.Customers = (await _dbConnection.QueryAsync<ItemCustomerEntity>(customersSql, new { id })).ToList();
        return item;
    }

    public async Task<(IEnumerable<ItemEntity> Items, int TotalCount, int Page)> Get(Guid? sellerId, Guid? customerId, int page, int pageSize)
    {
        // With a customer: the items of its seller that it can use, at its own price when it has one
        // (ic.version), else the default (i.version). Never another customer's version.
        string from = @"FROM items i
                        LEFT JOIN item_customers ic ON ic.item_id = i.id AND ic.customer_id = @CustomerId
                        JOIN item_versions v ON v.item_id = i.id AND v.version = COALESCE(ic.version, i.version)
                        WHERE (@SellerId IS NULL OR i.seller_id = @SellerId)
                          AND (@CustomerId IS NULL OR (i.seller_id = (SELECT seller_id FROM customers WHERE id = @CustomerId)
                                                       AND (NOT i.customers_only OR ic.customer_id IS NOT NULL)))";

        string countSql = $"SELECT COUNT(*) {from}";
        string dataSql = $@"SELECT i.id, i.seller_id, i.quantity, i.customers_only, v.version, v.name, v.price, COUNT(*) OVER() AS total_count
                            {from}
                            ORDER BY v.name, i.id
                            LIMIT @PageSize OFFSET @Offset";

        return await _dbConnection.QueryPage<ItemEntity>(dataSql, countSql, new { SellerId = sellerId, CustomerId = customerId }, page, pageSize);
    }

    public async Task<IEnumerable<ItemVersionEntity>> GetVersions(Guid itemId, Guid? customerId)
    {
        // No join to items: a version exists only while its item does (ON DELETE CASCADE).
        // With a customer: the default versions and its own, not another customer's.
        string sql = @"SELECT * FROM item_versions
                        WHERE item_id=@ItemId
                          AND (@CustomerId IS NULL OR customer_id IS NULL OR customer_id = @CustomerId)
                        ORDER BY version";

        return await _dbConnection.QueryAsync<ItemVersionEntity>(sql, new { itemId, customerId });
    }

    public async Task<IEnumerable<Guid>> GetIdsNotForCustomer(Guid[] itemIds, int?[] versions, Guid customerId)
    {
        // The item id of each invoice item the customer can't use, in request order: its item is unknown,
        // of another seller, or customers-only without this customer listed, or it names another
        // customer's version. A version the item doesn't have passes here and fails
        // fk_invoice_items_item_id_version on save.
        string sql = @"SELECT ii.item_id
                        FROM unnest(@ItemIds::uuid[], @Versions::int[]) WITH ORDINALITY AS ii(item_id, version, ord)
                        LEFT JOIN items i ON i.id = ii.item_id
                        WHERE i.id IS NULL
                           OR i.seller_id IS DISTINCT FROM (SELECT seller_id FROM customers WHERE id = @CustomerId)
                           OR (i.customers_only
                               AND NOT EXISTS (SELECT 1 FROM item_customers ic WHERE ic.item_id = i.id AND ic.customer_id = @CustomerId))
                           OR EXISTS (SELECT 1 FROM item_versions v
                                      WHERE v.item_id = ii.item_id AND v.version = ii.version AND v.customer_id <> @CustomerId)
                        ORDER BY ii.ord";

        return await _dbConnection.QueryAsync<Guid>(sql, new { itemIds, versions, customerId });
    }

    public async Task<Guid> Add(ItemEntity item)
    {
        // The item and its version 1 in one statement
        string sql = @"WITH new_item AS (
                            INSERT INTO items (seller_id, quantity, customers_only, version)
                            VALUES (@SellerId, @Quantity, @CustomersOnly, 1)
                            RETURNING id)
                        INSERT INTO item_versions (item_id, version, name, price)
                        SELECT id, 1, @Name, @Price FROM new_item
                        RETURNING item_id";

        return await _dbConnection.ExecuteScalarAsync<Guid>(sql, item);
    }

    public async Task Update(ItemEntity item)
    {
        // Sets the quantity and customers_only. Adds a default version only when the name or price
        // differs from the default one. A rename also adds a version for each customer with its own
        // price (same name, its price, the customer on the row) and points item_customers at it; the
        // default takes the next number, then the customers in customer id order.
        string sql = @"WITH item AS (
                            SELECT i.id, v.name, v.price,
                                   (SELECT MAX(version) FROM item_versions WHERE item_id = i.id) AS last_version
                            FROM items i
                            JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
                            WHERE i.id=@Id),
                        new_default AS (
                            SELECT id, last_version + 1 AS version FROM item
                            WHERE (name, price) IS DISTINCT FROM (@Name::varchar, @Price::numeric)),
                        new_customer AS (
                            SELECT ic.customer_id, own.price,
                                   item.last_version + 1 + ROW_NUMBER() OVER (ORDER BY ic.customer_id) AS version
                            FROM item
                            JOIN item_customers ic ON ic.item_id = item.id AND ic.version IS NOT NULL
                            JOIN item_versions own ON own.item_id = ic.item_id AND own.version = ic.version
                            WHERE item.name IS DISTINCT FROM @Name::varchar),
                        added AS (
                            INSERT INTO item_versions (item_id, version, name, price, customer_id)
                            SELECT id, version, @Name, @Price, NULL::uuid FROM new_default
                            UNION ALL
                            SELECT @Id, version, @Name, price, customer_id FROM new_customer),
                        customers_moved AS (
                            UPDATE item_customers ic SET version = nc.version
                            FROM new_customer nc
                            WHERE ic.item_id=@Id AND ic.customer_id = nc.customer_id)
                        UPDATE items i
                        SET quantity=@Quantity, customers_only=@CustomersOnly,
                            version = COALESCE((SELECT version FROM new_default), i.version)
                        WHERE i.id=@Id";

        await _dbConnection.ExecuteAsync(sql, item);
    }

    public async Task SetCustomer(Guid id, Guid customerId, decimal? price)
    {
        // Lists the customer on the item. With a price, the customer gets its own version (the default's
        // name, that price, the customer on the row), unless its own version already has that price.
        // Without a price, it gets the default price (version NULL).
        string sql = @"WITH item AS (
                            SELECT i.id, v.name,
                                   (SELECT MAX(version) FROM item_versions WHERE item_id = i.id) AS last_version,
                                   ic.version AS own_version, own.price AS own_price
                            FROM items i
                            JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
                            LEFT JOIN item_customers ic ON ic.item_id = i.id AND ic.customer_id=@CustomerId
                            LEFT JOIN item_versions own ON own.item_id = ic.item_id AND own.version = ic.version
                            WHERE i.id=@Id),
                        added AS (
                            INSERT INTO item_versions (item_id, version, name, price, customer_id)
                            SELECT id, last_version + 1, name, @Price, @CustomerId FROM item
                            WHERE @Price::numeric IS NOT NULL AND own_price IS DISTINCT FROM @Price::numeric
                            RETURNING version)
                        INSERT INTO item_customers (item_id, customer_id, version)
                        SELECT id, @CustomerId,
                               CASE WHEN @Price::numeric IS NULL THEN NULL ELSE COALESCE((SELECT version FROM added), own_version) END
                        FROM item
                        ON CONFLICT (item_id, customer_id) DO UPDATE SET version = EXCLUDED.version";

        await _dbConnection.ExecuteAsync(sql, new { id, customerId, price });
    }

    public async Task RemoveCustomer(Guid id, Guid customerId)
    {
        string sql = @"DELETE FROM item_customers
                        WHERE item_id=@Id AND customer_id=@CustomerId";

        await _dbConnection.ExecuteAsync(sql, new { id, customerId });
    }

    public async Task Delete(Guid id)
    {
        // invoice_items' foreign keys refuse an item that an invoice uses (400); its item_versions
        // and item_customers rows go with it (ON DELETE CASCADE).
        string sql = @"DELETE FROM items
                        WHERE id=@Id";

        await _dbConnection.ExecuteAsync(sql, new { id });
    }
}
