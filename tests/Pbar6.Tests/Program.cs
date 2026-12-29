using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Hosting;
using Pbar6.Scripting.Hosting.Logs;
using Pbar6.Tests.Running;
using Pbar6.Tests.Suites.Checks;
using Pbar6.Tests.Suites.Commands;
using Pbar6.Tests.Suites.Copying;
using Pbar6.Tests.Suites.Damage;
using Pbar6.Tests.Suites.Project;
using Pbar6.Tests.Suites.Running;
using Pbar6.Tests.Suites.Schemas;
using Pbar6.Tests.Suites.SelfTest;
using Pbar6.Tests.Suites.Sources;
using Pbar6.Tests.Suites.Speed;
using Pbar6.Tests.Suites.Topics;
using Pbar6.Tests.Suites.Undoing;
using Pbar6.Tests.Suites.Web;

IReadOnlyList<TestCase>[] suites =
[
    ProcessingTests.All, FormatTests.All, AttentionTests.All, AddingTests.All, SourceAndApiTests.All, TimeSliceTests.All, HermeticTests.All, EnvironmentTests.All, AlertTests.All, ManySourcesTests.All, ContractTests.All, SendingTests.All, ConsumerTests.All, MessageStoreTests.All, IndexNameTests.All, CalculatedNameTests.All, PlaceTests.All, MoveTests.All, IndexMemoryTests.All, SchemaChangeTests.All, SpeedTests.All, ManyPodsTests.All, TableTests.All, LeaseTests.All, SettingsTests.All, OldVersionTests.All, SimulationTests.All,
    RehearsalTests.All, DateTests.All, SideBySideTests.All, ReindexTests.All, CompareTests.All, PlantedErrorTests.All, VersionAndUndoTests.All, OldValueTests.All, UndoPermissionTests.All, RepairTests.All, DocumentCopyTests.All, TableCopyTests.All, DirectionTests.All, CopyScriptTests.All, CrashTests.All, KilledProcessTests.All, KilledStoreTests.All, ArchitectureTests.All, CommandTests.All, CompanyTests.All, DocumentTests.All, ClaudeTests.All, InitTests.All, FullWayTests.All, PersonTests.All, DeployTests.All, RemoteTests.All, DateRuleTests.All, LogTests.All, PageTests.All, MergeRequestTests.All, CommandFormTests.All, MonitorTests.All, ScheduleTests.All, MadeUpRecordTests.All, SmallStepTests.All,
];
using var loggers = LoggerFactory.Create(logging => logging.AddPbar6Logging(new LoggingSettings()));
return await new TestRunner(loggers.CreateLogger<TestRunner>()).Run(TestSelection.Choose(suites.SelectMany(suite => suite).ToList(), TestSelection.ReadWords(args, Environment.GetEnvironmentVariable(TestSelection.PartVariable))));
