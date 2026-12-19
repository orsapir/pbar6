namespace Pbar6.Web.Monitoring;

public sealed record ProgressView(long Read, long Written, long AlreadyRight, long Filtered, long Missing, long GoneFromSource, long PutAside, long Removed);
