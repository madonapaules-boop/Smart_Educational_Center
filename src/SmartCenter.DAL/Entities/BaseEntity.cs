namespace SmartCenter.DAL.Entities;

public interface ICenterScoped
{
    int CenterId { get; set; }
}

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public abstract class CenterScopedEntity : BaseEntity, ICenterScoped
{
    public int CenterId { get; set; } = 1;
}
