namespace Pbar6.Tool.Repository.Programs;

public interface IProgramSource
{
    Task Prepare(string projectPath);

    Task<T> Use<T>(string projectPath, Func<string, Task<T>> work);
}
