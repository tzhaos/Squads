using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Rollouts;

namespace Squads.Core.Monitor.Sessions;

public sealed class SessionSnapshotReader
{
    private readonly CodexSessionsOptions options;
    private readonly CodexRolloutParser parser;

    private SessionSnapshotReader(CodexSessionsOptions options, CodexRolloutParser parser)
    {
        this.options = options;
        this.parser = parser;
    }

    public SessionState[] ReadAll()
    {
        var store = new SessionStore(options);
        foreach (var path in Directory.EnumerateFiles(options.Root, "*.jsonl", SearchOption.AllDirectories))
        {
            var snapshot = parser.Parse(path);
            if (snapshot is not null)
            {
                store.ApplyRollout(snapshot);
            }
        }

        return store.AllSnapshot();
    }

    public SessionState[] ReadActive()
    {
        var store = new SessionStore(options);
        foreach (var path in Directory.EnumerateFiles(options.Root, "*.jsonl", SearchOption.AllDirectories))
        {
            var snapshot = parser.Parse(path);
            if (snapshot is not null)
            {
                store.ApplyRollout(snapshot);
            }
        }

        return store.ActiveSnapshot();
    }

    public static SessionSnapshotReader CreateDefault()
    {
        return new SessionSnapshotReader(CodexSessionsOptions.FromEnvironment(), new CodexRolloutParser());
    }
}
