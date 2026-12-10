namespace TransferApi.Api.Domain;

/// <summary>Outcome of a transfer attempt.</summary>
public enum TransferStatus
{
    /// <summary>Money moved and the balances were committed.</summary>
    Completed,

    /// <summary>The attempt was rejected by a business rule; no money moved. Kept for audit only.</summary>
    Failed
}
