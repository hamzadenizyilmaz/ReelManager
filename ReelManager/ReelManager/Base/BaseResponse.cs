namespace ReelManager.Base;

// BaseResponse is declared alongside BaseRequest; kept as a dedicated file per project layout.
public abstract class BaseEntityResponse : BaseResponse
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
