namespace PrintFleet.WorkTracker.Api.Services;

public class MicrosoftLoginOptions
{
    public bool Enabled { get; set; }
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
}
