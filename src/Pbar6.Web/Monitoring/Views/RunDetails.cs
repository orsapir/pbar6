using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Web.Monitoring.Views;

public sealed record RunDetails(RunView Run, IReadOnlyList<SeenWorker> Workers, IReadOnlyList<AttentionItem> Items, bool HasSameVersion);
