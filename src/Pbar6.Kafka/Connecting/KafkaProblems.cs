using Confluent.Kafka;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Kafka.Connecting;

public static class KafkaProblems
{
    private static readonly HashSet<ErrorCode> BelongToOneMessage = [ErrorCode.MsgSizeTooLarge, ErrorCode.InvalidMsg, ErrorCode.InvalidRecord, ErrorCode.PolicyViolation];

    private static readonly HashSet<ErrorCode> NeedAPerson =
    [
        ErrorCode.TopicAuthorizationFailed, ErrorCode.ClusterAuthorizationFailed, ErrorCode.GroupAuthorizationFailed, ErrorCode.TransactionalIdAuthorizationFailed,
        ErrorCode.UnknownTopicOrPart, ErrorCode.Local_UnknownTopic, ErrorCode.SaslAuthenticationFailed, ErrorCode.Local_Authentication, ErrorCode.Local_InvalidArg,
    ];

    public static WriteOutcome Judge(string cluster, Error error)
    {
        if (BelongToOneMessage.Contains(error.Code)) return WriteOutcome.Refused;
        if (NeedAPerson.Contains(error.Code)) throw new UserDecisionNeededException(Describe(cluster, error));
        return WriteOutcome.DatabaseBusy;
    }

    public static T Translate<T>(string cluster, Func<T> work)
    {
        try
        {
            return work();
        }
        catch (KafkaException problem)
        {
            throw NeedAPerson.Contains(problem.Error.Code) ? new UserDecisionNeededException(Describe(cluster, problem.Error)) : new TransientProblemException($"{cluster}: {problem.Error.Reason}", problem);
        }
    }

    private static string Describe(string cluster, Error error) => error.Code == ErrorCode.ClusterAuthorizationFailed
        ? $"{cluster} refused: {error.Reason}. Before Kafka 3.0, a sender without double messages needs the right IdempotentWrite. Ask for it, or set the option enable.idempotence to false."
        : $"{cluster} refused: {error.Reason}";
}
