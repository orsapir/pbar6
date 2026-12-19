using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Databases.Sources;

public interface IDatedSource : IRecordSource
{
    IDatedSource UseDateField(string field);

    IDatedSource During(TimeWindow window);
}
