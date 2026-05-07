using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRPerception.Orchestration;

namespace VRPerception.UI
{
    /// <summary>
    /// MainMenu scene controller: stores playlist selection and loads Task scene.
    /// </summary>
    public class MainMenuSceneController : MonoBehaviour
    {
        private enum LaunchMode
        {
            FullPlaylist,
            SingleEntry
        }

        [Header("Scene")]
        [SerializeField] private string taskSceneName = "Task";

        [Header("Playlist")]
        [SerializeField] private PlaylistSelector playlistSelector;
        [SerializeField] private LaunchMode launchMode = LaunchMode.FullPlaylist;
        [Tooltip("SingleEntry 模式下优先使用 PlaylistSelector 的条目下拉框。")]
        [SerializeField] private bool useSelectorEntryIndex = true;
        [Tooltip("SingleEntry 模式下，当未使用条目下拉时采用该索引（0-based）。")]
        [SerializeField] private int manualEntryIndex = 0;

        [Header("PXR Video Seethrough")]
        [SerializeField] private PXRVideoSeethroughToggle videoSeethroughToggle;
        [SerializeField] private bool enableSeethroughOnEnable = true;
        [SerializeField] private bool disableSeethroughBeforeLoad = true;
        [SerializeField] private float seethroughApplyDelaySeconds = 0.2f;

        private Coroutine _seethroughRoutine;

        private void OnEnable()
        {
            if (enableSeethroughOnEnable && videoSeethroughToggle != null)
            {
                videoSeethroughToggle.SetEnabled(true);
                RestartSeethroughRoutine();
            }
        }

        private void OnDisable()
        {
            if (_seethroughRoutine != null)
            {
                StopCoroutine(_seethroughRoutine);
                _seethroughRoutine = null;
            }
        }

        /// <summary>
        /// UI button hook: cache playlist selection and load Task scene.
        /// </summary>
        public void StartExperiment()
        {
            var playlist = playlistSelector != null ? playlistSelector.GetSelectedPlaylist() : null;
            var runSingleEntry = launchMode == LaunchMode.SingleEntry;
            var entryIndex = -1;
            if (runSingleEntry)
            {
                if (useSelectorEntryIndex && playlistSelector != null)
                {
                    entryIndex = playlistSelector.GetSelectedEntryIndex();
                }
                else
                {
                    entryIndex = Mathf.Max(0, manualEntryIndex);
                }
            }
            PlaylistLaunchState.SetLaunchSelection(playlist, entryIndex, runSingleEntry);

            if (_seethroughRoutine != null)
            {
                StopCoroutine(_seethroughRoutine);
                _seethroughRoutine = null;
            }

            if (disableSeethroughBeforeLoad && videoSeethroughToggle != null)
            {
                videoSeethroughToggle.SetEnabled(false);
            }

            if (string.IsNullOrWhiteSpace(taskSceneName))
            {
                Debug.LogError("[MainMenuSceneController] Task scene name is empty.");
                return;
            }

            SceneManager.LoadScene(taskSceneName);
        }

        public void SetLaunchModeFullPlaylist()
        {
            launchMode = LaunchMode.FullPlaylist;
        }

        public void SetLaunchModeSingleEntry()
        {
            launchMode = LaunchMode.SingleEntry;
        }

        public void SetManualEntryIndex(int index)
        {
            manualEntryIndex = Mathf.Max(0, index);
        }

        private void RestartSeethroughRoutine()
        {
            if (seethroughApplyDelaySeconds <= 0f)
            {
                return;
            }

            if (_seethroughRoutine != null)
            {
                StopCoroutine(_seethroughRoutine);
            }

            _seethroughRoutine = StartCoroutine(ApplySeethroughDelayed());
        }

        private IEnumerator ApplySeethroughDelayed()
        {
            yield return new WaitForSeconds(seethroughApplyDelaySeconds);

            if (enableSeethroughOnEnable && videoSeethroughToggle != null)
            {
                videoSeethroughToggle.SetEnabled(true);
            }

            _seethroughRoutine = null;
        }
    }
}
