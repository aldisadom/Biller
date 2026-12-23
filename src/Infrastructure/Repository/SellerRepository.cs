using Dapper;
using Domain.Entities;
using Domain.Repositories;
using System.Data;

namespace Infrastructure.Repository;

public class SellerRepository : ISellerRepository
{
    private readonly IDbConnection _dbConnection;

    public SellerRepository(IDbConnection dbConnection)
    {
        _dbConnection = dbConnection;
    }

    public async Task<SellerEntity?> Get(Guid id)
    {
        string sql = @"SELECT * FROM sellers
                        WHERE id=@Id";

        return await _dbConnection.QuerySingleOrDefaultAsync<SellerEntity>(sql, new { id });
    }

    public async Task<IEnumerable<SellerEntity>> Get(List<Guid> ids)
    {
        string sql = @"SELECT * FROM sellers
                        WHERE id = ANY(@Ids)";

        return await _dbConnection.QueryAsync<SellerEntity>(sql, new { ids });
    }

    public async Task<(IEnumerable<SellerEntity> Sellers, int TotalCount, int Page)> Get(Guid? userId, int page, int pageSize)
    {
        string filter = @"WHERE (@UserId IS NULL OR user_id = @UserId)";

        string countSql = $"SELECT COUNT(*) FROM sellers {filter}";
        string dataSql = $@"SELECT *, COUNT(*) OVER() AS total_count FROM sellers {filter}
                            ORDER BY company_name, id
                            LIMIT @PageSize OFFSET @Offset";

        return await _dbConnection.QueryPage<SellerEntity>(dataSql, countSql, new { UserId = userId }, page, pageSize);
    }

    public async Task<Guid> Add(SellerEntity seller)
    {
        string sql = @"INSERT INTO sellers
                        (user_id, company_name, street, city, email, phone, state, company_number, bank_name, bank_number)
                        VALUES (@UserId, @CompanyName, @Street, @City, @Email, @Phone, @State, @CompanyNumber, @BankName, @BankNumber)
                        RETURNING id";

        return await _dbConnection.ExecuteScalarAsync<Guid>(sql, seller);
    }

    public async Task Update(SellerEntity seller)
    {
        string sql = @"UPDATE sellers
                        SET company_name=@CompanyName, street=@Street, city=@City, email=@Email,
                            phone=@Phone, state=@State, company_number=@CompanyNumber, bank_name=@BankName, bank_number=@BankNumber
                        WHERE id=@Id";

        await _dbConnection.ExecuteAsync(sql, seller);
    }

    public async Task Delete(Guid id)
    {
        string sql = @"DELETE FROM sellers
                        WHERE id=@Id";

        await _dbConnection.ExecuteAsync(sql, new { id });
    }
}
