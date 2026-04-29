using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Rollouts;

namespace Squads.Core.Tests.Monitor.Rollouts;

public sealed class CodexRolloutParserTests
{
    [Fact]
    public void Parse_DerivesSessionProjectionFromJsonLines()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rollout-{Guid.NewGuid():N}.jsonl");
        var createdAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var toolAt = createdAt.AddMinutes(1);

        try
        {
            File.WriteAllLines(path,
            [
                JsonSerializer.Serialize(new
                {
                    timestamp = createdAt,
                    type = "session_meta",
                    payload = new
                    {
                        id = "session-1",
                        cwd = "D:\\Workspace\\Squads",
                        title = "Initial title"
                    }
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = toolAt,
                    type = "response_item",
                    payload = new
                    {
                        type = "function_call",
                        name = "shell_command"
                    }
                })
            ]);
            File.SetCreationTimeUtc(path, createdAt.UtcDateTime);
            File.SetLastWriteTimeUtc(path, toolAt.UtcDateTime);

            var snapshot = new CodexRolloutParser().Parse(path);

            Assert.NotNull(snapshot);
            Assert.Equal("session-1", snapshot.ExternalSessionId);
            Assert.Equal("D:\\Workspace\\Squads", snapshot.Cwd);
            Assert.Equal("Initial title", snapshot.Title);
            Assert.Equal("Running shell_command", snapshot.CurrentAction);
            Assert.Equal("shell_command", snapshot.CurrentToolName);
            Assert.Equal(toolAt, snapshot.CurrentActionUpdatedAt);
            Assert.Equal(SessionPhase.Processing, snapshot.Phase);
            Assert.NotNull(snapshot.Location);
            Assert.Equal(SessionLocationKind.Unknown, snapshot.Location.Kind);
            Assert.Equal("D:\\Workspace\\Squads", snapshot.Location.WorkingDirectory);
            Assert.Equal(SessionLocationConfidence.Low, snapshot.Location.Confidence);
            Assert.Single(snapshot.CandidateLocations);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
