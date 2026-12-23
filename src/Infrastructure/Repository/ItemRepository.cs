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

        // The listed customers, each with the price it gets at the current version: its own, else the
        // version's
        string customersSql = @"SELECT ic.customer_id, COALESCE(cp.price, v.price) AS price
                                FROM item_customers ic
                                JOIN customers c ON c.id = ic.customer_id
                                JOIN items i ON i.id = ic.item_id
                                JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
                                LEFT JOIN item_customer_prices cp ON cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = ic.customer_id
                                WHERE ic.item_id=@Id
                                ORDER BY c.company_name, c.id";

        item.Customers = (await _dbConnection.QueryAsync<ItemCustomerEntity>(customersSql, new { id })).ToList();

        // Each listed customer's own prices, at every version, oldest first
        string pricesSql = @"SELECT customer_id, version, price FROM item_customer_prices
                             WHERE item_id=@Id
                             ORDER BY version";

        ILookup<Guid, ItemCustomerPriceEntity> pricesByCustomer =
            (await _dbConnection.QueryAsync<(Guid CustomerId, int Version, decimal Price)>(pricesSql, new { id }))
            .ToLookup(p => p.CustomerId, p => new ItemCustomerPriceEntity { Version = p.Version, Price = p.Price });

        foreach (ItemCustomerEntity customer in item.Customers)
            customer.Prices = pricesByCustomer[customer.CustomerId].ToList();

        return item;
    }

    public async Task<(IEnumerable<ItemEntity> Items, int TotalCount, int Page)> Get(Guid? sellerId, Guid? customerId, int page, int pageSize)
    {
        // Each item at its current version. With a customer: the items of its seller that it can use,
        // at its own price at that version when it has one, else the version's; never another customer's.
        string from = @"FROM items i
                        JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
                        LEFT JOIN item_customer_prices cp ON cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = @CustomerId
                        WHERE (@SellerId IS NULL OR i.seller_id = @SellerId)
                          AND (@CustomerId IS NULL OR (i.seller_id = (SELECT seller_id FROM customers WHERE id = @CustomerId)
                                                       AND (NOT i.customers_only
                                                            OR EXISTS (SELECT 1 FROM item_customers ic WHERE ic.item_id = i.id AND ic.customer_id = @CustomerId))))";

        string countSql = $"SELECT COUNT(*) {from}";
        string dataSql = $@"SELECT i.id, i.seller_id, i.quantity, i.customers_only, v.version, v.name,
                                   COALESCE(cp.price, v.price) AS price, COUNT(*) OVER() AS total_count
                            {from}
                            ORDER BY v.name, i.id
                            LIMIT @PageSize OFFSET @Offset";

        return await _dbConnection.QueryPage<ItemEntity>(dataSql, countSql, new { SellerId = sellerId, CustomerId = customerId }, page, pageSize);
    }

    public async Task<IEnumerable<ItemVersionEntity>> GetVersions(Guid itemId, Guid? customerId)
    {
        // No join to items: a version exists only while its item does (ON DELETE CASCADE). Every
        // version, each at the customer's price at it when there is one, else the version's; without a
        // customer the join matches nothing.
        string sql = @"SELECT v.version, v.name, COALESCE(cp.price, v.price) AS price, v.changed_date
                        FROM item_versions v
                        LEFT JOIN item_customer_prices cp ON cp.item_id = v.item_id AND cp.version = v.version AND cp.customer_id = @CustomerId
                        WHERE v.item_id=@ItemId
                        ORDER BY v.version";

        return await _dbConnection.QueryAsync<ItemVersionEntity>(sql, new { itemId, customerId });
    }

    public async Task<IEnumerable<Guid>> GetIdsForCustomer(List<Guid> ids, Guid customerId)
    {
        // Which of these ids are items the customer can use: of its seller, and listed on the item when
        // it is customers-only
        string sql = @"SELECT i.id FROM items i
                        WHERE i.id = ANY(@Ids)
                          AND i.seller_id = (SELECT seller_id FROM customers WHERE id = @CustomerId)
                          AND (NOT i.customers_only
                               OR EXISTS (SELECT 1 FROM item_customers ic WHERE ic.item_id = i.id AND ic.customer_id = @CustomerId))";

        return await _dbConnection.QueryAsync<Guid>(sql, new { ids, customerId });
    }

    public async Task<ItemCustomerPriceCheckEntity?> GetCustomerPrice(Guid id, Guid customerId)
    {
        // The item's seller, the customer's price at the item's current version (null: none), whether
        // an invoice of that customer uses that version, and whether one uses the item at all; null
        // for an unknown item
        string sql = @"SELECT i.seller_id, i.version,
                               (SELECT cp.price FROM item_customer_prices cp
                                WHERE cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = @CustomerId) AS price,
                               EXISTS (SELECT 1 FROM invoice_items ii JOIN invoices inv ON inv.id = ii.invoice_id
                                       WHERE ii.item_id = i.id AND ii.version = i.version AND inv.customer_id = @CustomerId) AS invoices_use,
                               EXISTS (SELECT 1 FROM invoice_items ii JOIN invoices inv ON inv.id = ii.invoice_id
                                       WHERE ii.item_id = i.id AND inv.customer_id = @CustomerId) AS invoices_use_item
                        FROM items i
                        WHERE i.id=@Id";

        return await _dbConnection.QuerySingleOrDefaultAsync<ItemCustomerPriceCheckEntity>(sql, new { id, customerId });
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

    // false: no item has the id
    public async Task<bool> Update(ItemEntity item)
    {
        // Sets the quantity and customers_only, and adds the next version only when the name or price
        // differs from the current one. No customer price is carried: every customer is on the new
        // version's price until it gets its own there. Turning customers_only on (from off) lists
        // every customer whose invoices use the item, so those invoices stay editable, and gives each
        // customer it lists the item's price as its override at the resulting version (the same
        // price, so no invoice changes).
        string sql = @"WITH item AS (
                            SELECT i.id, i.version, i.customers_only, v.name, v.price
                            FROM items i
                            JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
                            WHERE i.id=@Id),
                        new_version AS (
                            INSERT INTO item_versions (item_id, version, name, price)
                            SELECT id, version + 1, @Name, @Price FROM item
                            WHERE (name, price) IS DISTINCT FROM (@Name::varchar, @Price::numeric)
                            RETURNING version, price),
                        invoice_customers_listed AS (
                            INSERT INTO item_customers (item_id, customer_id)
                            SELECT DISTINCT item.id, inv.customer_id
                            FROM item
                            JOIN invoice_items ii ON ii.item_id = item.id
                            JOIN invoices inv ON inv.id = ii.invoice_id
                            WHERE @CustomersOnly AND NOT item.customers_only
                            ON CONFLICT DO NOTHING
                            RETURNING item_id, customer_id),
                        listed_prices AS (
                            INSERT INTO item_customer_prices (item_id, version, customer_id, price)
                            SELECT listed.item_id, COALESCE((SELECT version FROM new_version), item.version), listed.customer_id,
                                   COALESCE((SELECT price FROM new_version), item.price)
                            FROM invoice_customers_listed listed, item
                            ON CONFLICT DO NOTHING)
                        UPDATE items i
                        SET quantity=@Quantity, customers_only=@CustomersOnly,
                            version = COALESCE((SELECT version FROM new_version), i.version)
                        WHERE i.id=@Id";

        return await _dbConnection.ExecuteAsync(sql, item) != 0;
    }

    public async Task SetCustomer(Guid id, Guid customerId, decimal? price)
    {
        // Lists the customer on the item. With a price, inserts it at the current version (ItemService
        // has checked there is none and no invoice of the customer uses that version; a second one
        // fails the primary key, so a price is never replaced). Without a price, deletes its price
        // there: the version's price from this version on.
        string sql = @"WITH item AS (
                            SELECT id, version FROM items WHERE id=@Id),
                        listed AS (
                            INSERT INTO item_customers (item_id, customer_id)
                            SELECT id, @CustomerId FROM item
                            ON CONFLICT DO NOTHING),
                        cleared AS (
                            DELETE FROM item_customer_prices cp
                            USING item
                            WHERE @Price::numeric IS NULL
                              AND cp.item_id = item.id AND cp.version = item.version AND cp.customer_id=@CustomerId)
                        INSERT INTO item_customer_prices (item_id, version, customer_id, price)
                        SELECT id, version, @CustomerId, @Price FROM item
                        WHERE @Price::numeric IS NOT NULL";

        await _dbConnection.ExecuteAsync(sql, new { id, customerId, price });
    }

    public async Task RemoveCustomer(Guid id, Guid customerId)
    {
        // Unlists the customer and deletes its price at the current version; its prices at older
        // versions stay, for the invoices on them
        string sql = @"WITH unlisted AS (
                            DELETE FROM item_customers WHERE item_id=@Id AND customer_id=@CustomerId)
                        DELETE FROM item_customer_prices cp
                        USING items i
                        WHERE i.id=@Id AND cp.item_id = i.id AND cp.version = i.version AND cp.customer_id=@CustomerId";

        await _dbConnection.ExecuteAsync(sql, new { id, customerId });
    }

    public async Task<bool> Delete(Guid id)
    {
        // invoice_items' foreign keys refuse an item that an invoice uses (400); its item_versions,
        // item_customers and item_customer_prices rows go with it (ON DELETE CASCADE). false: no
        // item has the id.
        string sql = @"DELETE FROM items
                        WHERE id=@Id";

        return await _dbConnection.ExecuteAsync(sql, new { id }) != 0;
    }
}
