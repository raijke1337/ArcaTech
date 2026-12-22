using System.Collections.Generic;
using System.Threading.Tasks;
using Arcatech.Stats;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace Arcatech
{
    public enum DestructionMode { SplitBox, DetachMesh, PrefabFragments }

    // The caller owns the source object's lifetime and visibility.
    [DisallowMultipleComponent]
    public sealed class DestructionVisualsComponent : MonoBehaviour
    {
        [SerializeField] private DestructionMode mode;
        [SerializeField] private GameObject[] fragmentPrefabs;
        [Header("Fragments")]
        [SerializeField, Range(2, 24)] private int fragmentCount = 8;
        [SerializeField, Min(0.1f), FormerlySerializedAs("lifetime")] private float fragmentLifetime = 4f;
        [SerializeField, FormerlySerializedAs("fragmentMaterial")] private Material cutMaterial;

        [Header("Fragment Motion")]
        [Tooltip("Speed away from the center of the collider in meters per second.")]
        [SerializeField, Min(0f), FormerlySerializedAs("fragmentSpeed")] private float radialSpeed = 5f;
        [Tooltip("Speed along the incoming hit direction in meters per second.")]
        [SerializeField, Min(0f)] private float impactSpeed = 2.5f;
        [Tooltip("Upward speed in meters per second.")]
        [SerializeField, Min(0f)] private float liftSpeed = 3f;
        [Tooltip("Angular speed around a random axis in radians per second.")]
        [SerializeField, Min(0f)] private float spinSpeed = 9f;

        [Header("Collision")]
        [SerializeField, Range(0, 31)] private int fragmentLayer;
        [SerializeField] private LayerMask excludeLayers;

        public void Shatter(Vector3 impactDirection) =>
            Shatter(gameObject, transform.position, impactDirection);

        public void Shatter(GameObject source, Vector3 origin, Vector3 impactDirection = default)
        {
            if (!source) return;
            var carry = impactDirection.normalized * impactSpeed + Vector3.up * liftSpeed;
            switch (mode)
            {
                case DestructionMode.SplitBox:
                    ShatterBox(source, carry);
                    break;
                case DestructionMode.DetachMesh:
                    DetachMeshes(source, origin, carry);
                    break;
                case DestructionMode.PrefabFragments:
                    if (fragmentPrefabs == null) return;
                    foreach (var prefab in fragmentPrefabs)
                    {
                        if (!prefab) continue;
                        var piece = Instantiate(prefab, source.transform.position, source.transform.rotation);
                        Launch(piece, source, origin, carry);
                    }
                    break;
            }
        }

        private void ShatterBox(GameObject source, Vector3 carry)
        {
            if (source.TryGetComponent<SkinnedMeshRenderer>(out var skin) && skin.enabled && skin.sharedMesh)
            {
                SplitSkin(skin, carry);
                return;
            }
            if (source.TryGetComponent<BoxCollider>(out var box))
            {
                SplitStatic(box, carry);
                return;
            }

            // A container may have individual hitboxes on its parts.
            foreach (Transform child in source.transform)
                if (child.gameObject.activeInHierarchy) ShatterBox(child.gameObject, carry);
        }

        private static Mesh Bake(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh();
            skin.BakeMesh(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void SplitSkin(SkinnedMeshRenderer skin, Vector3 carry)
        {
            var baked = Bake(skin);
            try
            {
                var pose = skin.transform;
                var bounds = baked.bounds;
                // Include the current pose even when a fixed collider was fitted in the bind pose.
                if (skin.TryGetComponent<BoxCollider>(out var box))
                    bounds.Encapsulate(new Bounds(box.center, box.size));
                var center = pose.TransformPoint(bounds.center);
                var scale = pose.lossyScale;
                var size = Vector3.Scale(bounds.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                size = Vector3.Max(size, Vector3.one * 0.001f);
                var geometry = new BoxFragmentMesh(skin, baked, center, size, cutMaterial);
                SplitArmorAsync(skin.gameObject, geometry, center, pose.rotation, size, carry);
            }
            finally { Destroy(baked); }
        }

        private void SplitStatic(BoxCollider box, Vector3 carry)
        {
            var source = box.gameObject;
            var pose = source.transform;
            var scale = pose.lossyScale;
            var size = Vector3.Scale(box.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            if (Mathf.Min(size.x, size.y, size.z) <= 0f) return;
            var center = pose.TransformPoint(box.center);
            var rotation = pose.rotation;
            var geometry = new BoxFragmentMesh(pose, center, rotation, size, cutMaterial);
            foreach (var bounds in SplitBox(geometry.Size, Mathf.Clamp(fragmentCount, 2, 24)))
                SpawnPiece(source, geometry.Slice(bounds), bounds, center, rotation, carry, geometry.IncludesSkinnedMeshes);
        }

        private async void SplitArmorAsync(GameObject source, BoxFragmentMesh geometry, Vector3 center,
            Quaternion rotation, Vector3 size, Vector3 carry)
        {
            // Random, transforms and Unity objects stay on the main thread.
            var boxes = SplitBox(size, Mathf.Clamp(fragmentCount, 2, 24));
            var token = destroyCancellationToken;
            var exit = Application.exitCancellationToken;
            try
            {
                var pieces = await Task.Run(() =>
                {
                    var result = new BoxFragmentMesh.Geometry[boxes.Count];
                    for (int i = 0; i < boxes.Count; i++)
                    {
                        if (token.IsCancellationRequested || exit.IsCancellationRequested) break;
                        result[i] = geometry.Slice(boxes[i]);
                    }
                    return result;
                });
                if (token.IsCancellationRequested || exit.IsCancellationRequested || !source) return;
                for (int i = 0; i < boxes.Count; i++)
                    SpawnPiece(source, pieces[i], boxes[i], center, rotation, carry, true);
            }
            catch (System.Exception exception) { Debug.LogException(exception, this); }
        }

        private void SpawnPiece(GameObject source, BoxFragmentMesh.Geometry geometry, Bounds bounds,
            Vector3 center, Quaternion rotation, Vector3 carry, bool fitMesh)
        {
            if (!geometry.HasTriangles) return;
            var mesh = geometry.Build(out var materials);
            var offset = rotation * bounds.center;
            var piece = CreatePiece(source, mesh, materials, center + offset, rotation, Vector3.one);
            var collider = piece.AddComponent<BoxCollider>();
            collider.center = fitMesh ? mesh.bounds.center : Vector3.zero;
            collider.size = fitMesh ? Vector3.Max(mesh.bounds.size * 0.96f, Vector3.one * 0.001f) : bounds.size * 0.96f;
            LaunchFragment(piece, source, offset, carry);
        }

        private static List<Bounds> SplitBox(Vector3 size, int count)
        {
            var fragments = new List<Bounds>(count) { new Bounds(Vector3.zero, size) };
            while (fragments.Count < count)
            {
                int largest = 0;
                for (int i = 1; i < fragments.Count; i++)
                {
                    var candidate = fragments[i].size;
                    var current = fragments[largest].size;
                    if (candidate.x * candidate.y * candidate.z > current.x * current.y * current.z)
                        largest = i;
                }

                var bounds = fragments[largest];
                var lengths = bounds.size;
                int axis = lengths.x >= lengths.y ? 0 : 1;
                if (lengths.z > lengths[axis]) axis = 2;

                var min = bounds.min;
                var max = bounds.max;
                float cut = Mathf.Lerp(min[axis], max[axis], Random.Range(0.35f, 0.65f));
                var firstMax = max;
                firstMax[axis] = cut;
                var secondMin = min;
                secondMin[axis] = cut;

                var first = new Bounds();
                first.SetMinMax(min, firstMax);
                fragments[largest] = first;

                var second = new Bounds();
                second.SetMinMax(secondMin, max);
                fragments.Add(second);
            }

            return fragments;
        }

        private static GameObject CreatePiece(GameObject source, Mesh mesh, Material[] materials,
            Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var piece = new GameObject(source.name + " Fragment");
            piece.transform.SetPositionAndRotation(position, rotation);
            piece.transform.localScale = scale;
            piece.AddComponent<DestructibleFragment>().SetMesh(mesh, materials);
            return piece;
        }

        private void DetachMeshes(GameObject source, Vector3 origin, Vector3 carry)
        {
            foreach (var renderer in source.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                {
                    mesh = Bake(skin);
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                    mesh = Instantiate(filter.sharedMesh);
                else continue;

                var pose = renderer.transform;
                var piece = CreatePiece(source, mesh, DamageFeedbackComponent.GetFragmentMaterials(renderer),
                    pose.position, pose.rotation, pose.lossyScale);
                var box = piece.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = Vector3.Max(mesh.bounds.size * 0.85f, Vector3.one * 0.001f);
                Launch(piece, source, origin, carry);
            }
        }

        private void Launch(GameObject piece, GameObject source, Vector3 origin, Vector3 carry)
        {
            var collider = piece.GetComponentInChildren<Collider>();
            var center = collider ? collider.bounds.center : piece.transform.position;
            var direction = Vector3.ProjectOnPlane(center - origin, Vector3.up);
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            LaunchFragment(piece, source, direction, carry);
        }

        private void LaunchFragment(GameObject piece, GameObject source, Vector3 direction, Vector3 carry)
        {
            Destroy(piece, fragmentLifetime);
            if (piece.scene != source.scene) SceneManager.MoveGameObjectToScene(piece, source.scene);
            foreach (var part in piece.GetComponentsInChildren<Collider>())
            {
                part.gameObject.layer = fragmentLayer;
                part.excludeLayers |= excludeLayers;
            }
            if (!piece.TryGetComponent<Rigidbody>(out var body)) body = piece.AddComponent<Rigidbody>();
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearVelocity = direction.normalized * radialSpeed + carry;
            body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, spinSpeed);
            body.angularVelocity = Random.onUnitSphere * spinSpeed;
        }
    }
}
