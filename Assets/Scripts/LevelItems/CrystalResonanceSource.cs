using UnityEngine;

namespace Arcatech.Lewding
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DestructibleEntity))]
    public sealed class CrystalResonanceSource : MonoBehaviour
    {
        [SerializeField] private CrystalResonanceZone resonanceZone;

        private DestructibleEntity destructible;

        private void Awake()
        {
            destructible = GetComponent<DestructibleEntity>();
        }

        private void OnEnable() => destructible.Shattered += OnShattered;

        private void OnDisable()
        {
            if (destructible) destructible.Shattered -= OnShattered;
        }

        private void OnShattered(BaseGameEntityComponent attacker)
        {
            if (resonanceZone) resonanceZone.gameObject.SetActive(false);
        }
    }
}
