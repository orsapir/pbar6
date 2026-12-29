using Pbar6.Scripting.Commands.Permitting;

namespace Pbar6.Web.Places;

public sealed record PlaceQuestions(IReadOnlyList<PersonQuestion> Questions, IReadOnlyList<string> Where);
