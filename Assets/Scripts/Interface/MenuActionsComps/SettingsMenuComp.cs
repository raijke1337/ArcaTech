using Arcatech.SaveSystem;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public class SettingsMenuComp : MonoBehaviour
    {
        [SerializeField] private Toggle streamerModeToggle;
        private SaveManager saveManager;

        private void OnEnable()
        {
            if (!streamerModeToggle) return;
            saveManager = SaveManager.Instance;
            streamerModeToggle.SetIsOnWithoutNotify(saveManager.StreamerMode);
            streamerModeToggle.onValueChanged.AddListener(saveManager.SetStreamerMode);
            saveManager.StreamerModeChanged += SyncStreamerMode;
        }

        private void OnDisable()
        {
            if (!saveManager) return;
            if (streamerModeToggle)
                streamerModeToggle.onValueChanged.RemoveListener(saveManager.SetStreamerMode);
            saveManager.StreamerModeChanged -= SyncStreamerMode;
        }

        private void SyncStreamerMode(bool enabled) => streamerModeToggle.SetIsOnWithoutNotify(enabled);

        public void OnReset()
        {
            Debug.Log($"Settings reset NYI");
        }
        public void OnSave()
        {
            Debug.Log($"Settings save NYI");
        }

        public void NewSetting(string typ)
        {
            Debug.Log($"Chaned setting {typ} NYI");
        }
    }
}
