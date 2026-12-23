namespace Satellite.DataBlockSnapshot.Capture
{
    /// <summary>Progress for one block, as the window shows it.</summary>
    public sealed class CaptureProgress
    {
        public CaptureProgress(string dataBlock, CaptureOutcome outcome, string detail)
        {
            DataBlock = dataBlock;
            Outcome = outcome;
            Detail = detail;
        }

        public string DataBlock { get; }
        public CaptureOutcome Outcome { get; }
        public string Detail { get; }
    }
}
