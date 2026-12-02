using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Vault.Files;

/// <summary>
/// Regarde un dossier par le système (<see cref="FileSystemWatcher"/>) : ce qu'y écrit la synchronisation d'un autre poste
/// (Proton Drive, OneDrive…) comme ce qu'y écrit ce poste. Les chemins changés s'accumulent, et partent ensemble après un
/// moment de calme : une écriture se fait en plusieurs gestes (un fichier voisin, puis un remplacement), une
/// synchronisation apporte souvent plusieurs fichiers d'un coup.
/// </summary>
/// <param name="quiet">Le calme attendu avant de dire ce qui a changé ; une seconde et demie par défaut.</param>
public sealed class DiskWatcher(TimeSpan? quiet = null) : IDiskWatcher
{
    private readonly TimeSpan _quiet = quiet ?? TimeSpan.FromSeconds(1.5);

    /// <inheritdoc/>
    public IDisposable Watch(string folder, Action<IReadOnlyList<string>> changed)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(changed);
        return new Watching(folder, changed, _quiet);
    }

    /// <summary>Un dossier regardé, jusqu'à sa libération.</summary>
    private sealed class Watching : IDisposable
    {
        private readonly FileSystemWatcher _system;
        private readonly Action<IReadOnlyList<string>> _changed;
        private readonly TimeSpan _quiet;
        private readonly Timer _timer;
        private readonly object _gate = new();
        private readonly string _root;
        private HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);
        private bool _disposed;

        public Watching(string folder, Action<IReadOnlyList<string>> changed, TimeSpan quiet)
        {
            _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            _changed = changed;
            _quiet = quiet;
            _timer = new Timer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _system = new FileSystemWatcher(_root)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                InternalBufferSize = 64 * 1024,
            };
            _system.Changed += (_, e) => Note(e.FullPath);
            _system.Created += (_, e) => Note(e.FullPath);
            _system.Deleted += (_, e) => Note(e.FullPath);
            _system.Renamed += (_, e) =>
            {
                Note(e.OldFullPath);
                Note(e.FullPath);
            };
            // Trop de changements d'un coup, ou le dossier perdu un moment : tout a pu changer.
            _system.Error += (_, _) => NoteEverything();
            _system.EnableRaisingEvents = true;
        }

        private void Note(string fullPath)
        {
            var relative = Path.GetRelativePath(_root, fullPath).Replace('\\', '/');
            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            {
                return;
            }
            Add(relative);
        }

        private void NoteEverything() => Add(IDiskWatcher.Everything);

        private void Add(string path)
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }
                _paths.Add(path);
                _timer.Change(_quiet, Timeout.InfiniteTimeSpan);
            }
        }

        private void Flush()
        {
            HashSet<string> paths;
            lock (_gate)
            {
                if (_disposed || _paths.Count == 0)
                {
                    return;
                }
                paths = _paths;
                _paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
            _changed(paths.Contains(IDiskWatcher.Everything) ? [IDiskWatcher.Everything] : [.. paths.Order(StringComparer.Ordinal)]);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;
            }
            _system.EnableRaisingEvents = false;
            _system.Dispose();
            _timer.Dispose();
        }
    }
}
