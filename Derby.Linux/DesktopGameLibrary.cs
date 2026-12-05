namespace Derby.Linux;

internal sealed class DesktopGameLibrary(GameLibrary library, IDesktopDialogs dialogs, Action<GameLibraryEntry> open)
{
    private const string ChooseFolder = "Change folder...";
    private const string All = "All games";
    private const string Search = "Search...";
    private const string Recent = "Recent games";
    private const string Next = "Next page";
    private const string Previous = "Previous page";
    private const int PageSize = 100;

    internal void Show()
    {
        while (true)
        {
            string message = library.Folder is string folder ? $"Folder: {folder}" : "Choose a folder containing your Spectrum media.";
            if (library.SaveError is string error)
                message += $"\n{error}";
            string? action = dialogs.ChooseAction("Game Library", message,
                library.Folder == null ? [ChooseFolder, Recent] : [All, Search, Recent, ChooseFolder]);
            switch (action)
            {
                case ChooseFolder:
                    if (dialogs.ChooseFolder("Choose Game Library Folder") is string path)
                    {
                        if (Directory.Exists(path))
                            library.SetFolder(path);
                        else
                            dialogs.ShowMessage("That game folder is no longer available.");
                    }
                    break;
                case All or Search:
                    string? query = action == Search ? dialogs.PromptText("Search Game Library", "Search by title or filename:") : "";
                    if (query != null && BrowseFolder(query))
                        return;
                    break;
                case Recent:
                    if (Browse("Recent Games", "Most recently opened first.", library.Recent.ToArray()))
                        return;
                    break;
                default:
                    return;
            }
        }
    }

    private bool BrowseFolder(string query)
    {
        if (library.Folder is not string folder || !Directory.Exists(folder))
        {
            dialogs.ShowMessage("The saved folder is unavailable. Choose another folder in Game Library.");
            return false;
        }

        GameLibraryEntry[] entries;
        try
        {
            string[] words = GameLibrary.SearchWords(query);
            entries = GameLibrary.ScanFolder(folder, CancellationToken.None).Where(entry => entry.Matches(words)).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            dialogs.ShowMessage($"The game folder could not be read.\n{ex.Message}");
            return false;
        }
        return Browse("Game Library", query.Length == 0 ? "All games." : $"Results for: {query}", entries);
    }

    private bool Browse(string title, string message, GameLibraryEntry[] entries)
    {
        if (entries.Length == 0)
        {
            dialogs.ShowMessage("No matching media found.");
            return false;
        }

        for (int start = 0; ;)
        {
            int end = Math.Min(start + PageSize, entries.Length);
            var rows = new Dictionary<string, GameLibraryEntry>(StringComparer.Ordinal);
            for (int index = start; index < end; index++)
            {
                GameLibraryEntry entry = entries[index];
                string name = entry.FileName.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
                string row = $"{index + 1}. {name}";
                if (entry.LastOpened is DateTimeOffset opened)
                    row += $" | {opened.ToLocalTime():g}";
                if (entry.LastOpened.HasValue && !File.Exists(entry.Path))
                    row += " | Missing";
                rows.Add(row, entry);
            }

            var actions = rows.Keys.ToList();
            if (start > 0)
                actions.Add(Previous);
            if (end < entries.Length)
                actions.Add(Next);
            string? selected = dialogs.ChooseAction(title, $"{message}\nShowing {start + 1}-{end} of {entries.Length}.", actions.ToArray());
            if (selected == Previous && start > 0)
                start -= PageSize;
            else if (selected == Next && end < entries.Length)
                start += PageSize;
            else if (selected != null && rows.TryGetValue(selected, out GameLibraryEntry? entry))
            {
                if (!File.Exists(entry.Path))
                {
                    dialogs.ShowMessage("That file is no longer available.");
                    continue;
                }
                open(entry);
                return true;
            }
            else
                return false;
        }
    }
}
