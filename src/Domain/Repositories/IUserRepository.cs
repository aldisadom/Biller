using Domain.Entities;

namespace Domain.Repositories;

public interface IUserRepository
{
    Task<UserEntity?> Get(Guid id);
    Task<IEnumerable<UserEntity>> Get(List<Guid> ids);
    Task<UserEntity?> Get(string email);
    Task<(IEnumerable<UserEntity> Users, int TotalCount, int Page)> Get(int page, int pageSize);
    Task<Guid> Add(UserEntity user);
    Task Update(UserEntity user);
    Task Delete(Guid id);
}
