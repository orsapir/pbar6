namespace Pbar6.Core.Problems;

public sealed class TransientProblemException(string message, Exception? inner = null) : Exception(message, inner);
