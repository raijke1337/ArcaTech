using System.Collections.Generic;
using Arcatech.Units;
using UnityEngine;

namespace Arcatech.Items
{
    public class EquipmentCostumeBoobsPusher : MonoBehaviour, IEquipmentPart
    {
        [SerializeField] private string blendShapeName = "BreastsPushed";
        [SerializeField, Range(0f, 100f)] private float blendShapeValue = 100f;

        [System.Serializable]
        private struct ShapeSetting
        {
            public string Name;
            [Range(0f, 100f)] public float Weight;
        }

        [SerializeField] private ShapeSetting[] additionalBlendShapes = System.Array.Empty<ShapeSetting>();

        private readonly Dictionary<(SkinnedMeshRenderer Renderer, Mesh Mesh, int Index), float> saved = new();

        public void OnEquip()
        {
            var root = transform.parent;
            if (root == null)
            {
                Debug.LogWarning($"{nameof(EquipmentCostumeBoobsPusher)}: у объекта нет родителя", this);
                return;
            }

            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer == null || renderer.sharedMesh == null)
                    continue;

                ApplyShape(renderer, blendShapeName, blendShapeValue);
                foreach (var shape in additionalBlendShapes)
                    ApplyShape(renderer, shape.Name, shape.Weight);
            }
        }

        private void ApplyShape(SkinnedMeshRenderer renderer, string shapeName, float weight)
        {
            if (string.IsNullOrWhiteSpace(shapeName))
                return;

            var mesh = renderer.sharedMesh;
            int index = mesh.GetBlendShapeIndex(shapeName);
            if (index < 0)
                return;

            var key = (renderer, mesh, index);
            if (!saved.ContainsKey(key))
                saved.Add(key, renderer.GetBlendShapeWeight(index));

            renderer.SetBlendShapeWeight(index, weight);
        }

        public void OnRemove()
        {
            foreach (var pair in saved)
            {
                var (renderer, mesh, index) = pair.Key;
                if (renderer == null || mesh == null || renderer.sharedMesh != mesh || index >= mesh.blendShapeCount)
                    continue;

                renderer.SetBlendShapeWeight(index, pair.Value);
            }

            saved.Clear();
        }

        private void OnDestroy()
        {
            // Если костюм удалили, не вызвав OnUnequip, шейп не останется нажатым
            OnRemove();
        }

        public void TriggerState(StateMachineNotifyType notification)
        { }
    }
}
