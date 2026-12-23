using Dapper;
using Domain.Entities;
using Domain.Repositories;
using System.Data;

namespace Infrastructure.Repository;

public class UserRepository : IUserRepository
{
    private readonly IDbConnection _dbConnection;

    public UserRepository(IDbConnection dbConnection)
    {
        _dbConnection = dbConnection;
    }

    public async Task<UserEntity?> Get(Guid id)
    {
        string sql = @"SELECT * FROM users
                        WHERE id=@Id";

        return await _dbConnection.QuerySingleOrDefaultAsync<UserEntity>(sql, new { id });
    }

    public async Task<IEnumerable<UserEntity>> Get(List<Guid> ids)
    {
        string sql = @"SELECT * FROM users
                        WHERE id = ANY(@Ids)";

        return await _dbConnection.QueryAsync<UserEntity>(sql, new { ids });
    }

    public async Task<UserEntity?> Get(string email)
    {
        string sql = @"SELECT * FROM users
                        WHERE email=@email";

        return await _dbConnection.QuerySingleOrDefaultAsync<UserEntity>(sql, new { email });
    }

    public async Task<(IEnumerable<UserEntity> Users, int TotalCount, int Page)> Get(int page, int pageSize)
    {
        string countSql = "SELECT COUNT(*) FROM users";
        string dataSql = @"SELECT *, COUNT(*) OVER() AS total_count FROM users
                            ORDER BY last_name, name, id
                            LIMIT @PageSize OFFSET @Offset";

        return await _dbConnection.QueryPage<UserEntity>(dataSql, countSql, new { }, page, pageSize);
    }

    public async Task<Guid> Add(UserEntity user)
    {
        string sql = @"INSERT INTO users
                        (name, last_name, email, password, salt)
                        VALUES (@Name, @LastName, @Email, @Password, @Salt)
                        RETURNING id";

        return await _dbConnection.ExecuteScalarAsync<Guid>(sql, user);
    }

    public async Task Update(UserEntity user)
    {
        string sql = @"UPDATE users
                        SET name=@Name, last_name=@LastName
                        WHERE id=@Id";

        await _dbConnection.ExecuteAsync(sql, user);
    }

    public async Task Delete(Guid id)
    {
        string sql = @"DELETE FROM users
                        WHERE id=@Id";

        await _dbConnection.ExecuteAsync(sql, new { id });
    }
}
