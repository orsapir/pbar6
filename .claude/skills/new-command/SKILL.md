---
name: new-command
description: Adds a command to pbar, such as `pbar SOMETHING`, `pbar SCRIPT something`, or a command for checks or message stores, or adds an option to a command that exists. Use it when someone wants pbar to show or do something new from the command line. For a new script use new-reflow, and for other changes of the code use change-platform.
---

# Add a command

A command is one class and one line that registers it.

1. **Check that it is new.** Run `./pbar.cmd`, `./pbar.cmd orders-details`, `./pbar.cmd orders-hermetic` and `./pbar.cmd orders-events-store`. Each one lists its commands. When one of them does nearly the same, add an option to it instead, and continue with step 5.
2. **Agree on it.** Tell the person in one table: the name, the words and options after it, what it shows, and if it writes anything. Wait for a yes.
3. **Choose the place.**

   | The command is about | Folder of the class | Register it in | Example to read |
   | --- | --- | --- | --- |
   | All scripts | `src/Pbar6.Tool/Commands/Scripts` | `src/Pbar6.Tool/Program.cs` | `ListCommand.cs` |
   | A data source | `src/Pbar6.Tool/Commands/Data` | `src/Pbar6.Tool/Program.cs` | `PanelsCommand.cs` |
   | A reflow, before it runs | `src/Pbar6.Scripting/Commands/Previewing` | `src/Pbar6.Scripting/Hosting/ScriptServices.cs` | `TryCommand.cs` |
   | A run | `src/Pbar6.Scripting/Commands/Running`, or `Finishing` when it ends a run | `src/Pbar6.Scripting/Hosting/ScriptServices.cs` | `StatusCommand.cs` |
   | A check | `src/Pbar6.Hermetic/Commands/Looking`, or `Judging` | `src/Pbar6.Hermetic/Commands/HermeticServices.cs` | `TraceCommand.cs` |
   | A message store | `src/Pbar6.Kafka/Storing` | `src/Pbar6.Kafka/Storing/MessageStore.cs` | `StoreStatusCommand.cs` |

   When the folder has 7 code files already, make a new folder next to it.
4. **Write the class and register it.** This is a whole command, `pbar owners`:

   ```csharp
   using Pbar6.Core.Problems;
   using Pbar6.Scripting.Commands.Choosing;
   using Pbar6.Scripting.Commands.Output;
   using Pbar6.Tool.Repository;

   namespace Pbar6.Tool.Commands.Scripts;

   public sealed class OwnersCommand(ScriptCatalog catalog, CommandArguments arguments, ICommandOutput output) : INamedCommand
   {
       public static string Name => "owners";

       public static string Description => "Shows who owns which scripts. Options: --only OWNER";

       public Task<int> Execute(CancellationToken cancellation)
       {
           var wanted = arguments.Find("only");
           var owners = catalog.FindAll().GroupBy(script => script.Description?.Owner ?? "nobody").Where(scripts => wanted is null || scripts.Key == wanted).ToList();
           if (owners.Count == 0) throw new UserDecisionNeededException($"Nobody called '{wanted}' owns a script. Use 'pbar owners' to see all owners.");
           foreach (var scripts in owners) output.Show($"  {scripts.Key,-20} {string.Join(", ", scripts.Select(script => script.Name))}");
           return Task.FromResult(ExitCode.Success);
       }
   }
   ```

   Register it next to the others, in the order in which the help should show it:

   ```csharp
   services.AddCommand<OwnersCommand>();
   ```

   Ask for everything that the command needs in its constructor. When it needs a new class, register that class there too, with `services.AddSingleton<ClassName>()`.
5. **Read the words and options** with `CommandArguments`:

   | Typed | Code |
   | --- | --- |
   | `./pbar.cmd fields country` | `arguments.RequireWord(0, "the name of a field")`. Without the word, the person reads "This command needs the name of a field." |
   | A word that may be missing | `arguments.FindWord(0)` |
   | `--only OWNER` | `arguments.Find("only")`, or `arguments.Require("only")` when it is needed |
   | `--records 50` | `arguments.FindNumber("records")` |
   | `--json` | `arguments.Has("json")` |
   | `--on PLACE` | Nothing. It works by itself |

6. **Write a test** in `tests/Pbar6.Tests/Suites/Commands/CommandTests.cs`. Copy `ListShowsScripts`: it creates the command with `RecordedOutput` and looks at the lines. Add it to the list `All`. Run only these tests:

   ```bash
   company/dotnet.cmd run --project tests/Pbar6.Tests -- "command"
   ```

   They also find a command that is not registered, has no explanation, or is missing in `docs/commands.md` or on the web pages.
7. **Try it.** Run `./pbar.cmd` or `./pbar.cmd SCRIPT`, and see the command in the list. Run it, run it without its word or option, and run it with a wrong one. Every answer must tell a person what to do next. When it needs databases, ask the person to start `.\pbar playground` in PowerShell first.
8. **Explain it.** Add one line to the right table in `docs/commands.md`: how it works, and what it changes. When it changes the data of a database, also add it to the first table there.
9. **Show it on the web pages.** Add a form to the right file in `src/Pbar6.Web/Commands/Catalog`: `ReflowCommands`, `CheckCommands`, `StoreCommands` or `ToolCommands`. Copy a similar one, and choose the right `CommandEffect`, because the pages warn people with it.
10. **Finish.** Run all tests with `company/dotnet.cmd run --project tests/Pbar6.Tests`, then `./pbar.cmd check`.

Rules:
- The name is one short word in small letters, at most 12 letters long. A command of the tool must not have the name of a folder in `scripts`, because nobody could start that script then.
- The class only reads the words, asks other classes and shows the answer. Longer logic goes into its own class, with its own test.
- Show everything with `ICommandOutput`, never with the console. Pass `cancellation` on, so that Ctrl+C works.
- When the person must do something, throw `UserDecisionNeededException` with one sentence that says what. The command then ends with an error and without a list of code lines.
- Return `ExitCode.Success` only when everything is right. Pull requests and OpenShift look at this number.
- A command that changes data of a database must use a run, because only a run has checks. When it seems to need its own way to write, stop and ask the person.
- A command that changes something in production says so with `NeedsPersonInProduction`. pbar6 then asks the person twice.
- A command that can change data only shows what it would do, until the person adds an option, as `compare` does with `--repair`.
- A command that deletes something does it only with the option `--may-delete` (`DeletePermission.Option`), says so with `MayDelete`, and its `Description` says that it can't be undone. pbar6 then asks the person before it starts. Without the option, it shows what it would delete.
- No comments in the code. Use names that explain themselves.
