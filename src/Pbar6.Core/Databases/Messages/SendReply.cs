using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Databases.Messages;

public sealed record SendReply(OutgoingMessage Message, WriteOutcome Outcome, string Place, string? Reason = null);
