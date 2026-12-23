namespace Satellite.DataBlockSnapshot.Capture
{
    /// <summary>How one data block ended up.</summary>
    public enum CaptureOutcome
    {
        Pending,
        Working,
        Written,
        Missing,
        Failed,
        Cancelled
    }
}
