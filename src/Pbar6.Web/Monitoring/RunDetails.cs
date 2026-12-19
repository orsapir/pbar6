using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Web.Monitoring;

public sealed record RunDetails(RunView Run, IReadOnlyList<SeenWorker> Workers, IReadOnlyList<AttentionItem> Items, bool HasSameVersion);
