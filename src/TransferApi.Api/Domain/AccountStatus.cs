namespace TransferApi.Api.Domain;

/// <summary>Lifecycle state of an account. Only <see cref="Active"/> accounts may take part in a transfer.</summary>
public enum AccountStatus
{
    Active,
    Suspended,
    Closed
}
