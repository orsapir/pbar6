using Pbar6.Core.Databases.Sources;

namespace Pbar6.Scripting.Assembling;

public sealed record ConnectedReader(string Name, IRecordReader Records, JsonSerializerOptions RowFormat);
