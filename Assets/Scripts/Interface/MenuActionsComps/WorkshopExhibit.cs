using Arcatech.Items;
using Arcatech.SaveSystem;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.UI
{
    /// <summary>A permanent display stand with a model revealed by a gallery blueprint.</summary>
    public sealed class WorkshopExhibit : MonoBehaviour
    {
        [SerializeField] private ItemSO blueprint;
        [Tooltip("A child object containing the display model. The stand itself stays active.")]
        [SerializeField] private GameObject assembledModel;
        [Tooltip("Optional world-space position of the selection label.")]
        [SerializeField] private Transform markerAnchor;
        [SerializeField] private UnityEvent onExplore;

        public string BlueprintId => blueprint ? blueprint.ID : string.Empty;
        public Vector3 MarkerPosition => markerAnchor ? markerAnchor.position : transform.position;

        public bool IsUnlocked(MetaProgressData progress) =>
            !string.IsNullOrEmpty(BlueprintId) && progress.unlockedGalleryBlueprints.Contains(BlueprintId);

        public void Refresh(MetaProgressData progress)
        {
            if (assembledModel && assembledModel != gameObject)
                assembledModel.SetActive(IsUnlocked(progress));
        }

        public void Explore() => onExplore?.Invoke();
    }
}
