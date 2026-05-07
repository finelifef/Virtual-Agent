namespace VRPerception.Orchestration
{
    /// <summary>
    /// Cross-scene cache for the playlist selected in MainMenu.
    /// </summary>
    public static class PlaylistLaunchState
    {
        private static TaskPlaylist _selectedPlaylist;
        private static int _startEntryIndex = -1;
        private static bool _runSingleEntry;

        /// <summary>
        /// Current selected playlist (may be null).
        /// </summary>
        public static TaskPlaylist SelectedPlaylist => _selectedPlaylist;
        public static int StartEntryIndex => _startEntryIndex;
        public static bool RunSingleEntry => _runSingleEntry;

        /// <summary>
        /// Store selected playlist for next scene.
        /// </summary>
        public static void SetSelectedPlaylist(TaskPlaylist playlist)
        {
            _selectedPlaylist = playlist;
            _startEntryIndex = -1;
            _runSingleEntry = false;
        }

        /// <summary>
        /// Store selected playlist and launch behavior for next scene.
        /// </summary>
        public static void SetLaunchSelection(TaskPlaylist playlist, int startEntryIndex, bool runSingleEntry)
        {
            _selectedPlaylist = playlist;
            _startEntryIndex = startEntryIndex;
            _runSingleEntry = runSingleEntry;
        }

        /// <summary>
        /// Fetch and clear the stored launch selection.
        /// </summary>
        public static void ConsumeLaunchSelection(out TaskPlaylist playlist, out int startEntryIndex, out bool runSingleEntry)
        {
            playlist = _selectedPlaylist;
            startEntryIndex = _startEntryIndex;
            runSingleEntry = _runSingleEntry;
            Clear();
        }

        /// <summary>
        /// Fetch and clear the stored playlist.
        /// </summary>
        public static TaskPlaylist ConsumeSelectedPlaylist()
        {
            ConsumeLaunchSelection(out var playlist, out _, out _);
            return playlist;
        }

        /// <summary>
        /// Clear stored playlist.
        /// </summary>
        public static void Clear()
        {
            _selectedPlaylist = null;
            _startEntryIndex = -1;
            _runSingleEntry = false;
        }
    }
}
