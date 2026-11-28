#nullable enable
using System;
using System.Threading;
using UnityEngine;

namespace SeweralIdeas.ObjectPooling
{
    /// <summary>
    /// What makes a component an <see cref="ISpawnablePart"/> of a <see cref="Spawnable"/>: the component forwards its Awake,
    /// Start and OnDestroy here, and keeps the root that <see cref="Awake{T}"/> returns (see <see cref="ISpawnablePart"/>).
    ///
    /// The root, the nearest <see cref="Spawnable"/> at or above the part, spawns its parts after itself and despawns them
    /// (last first) before itself; it keeps whether each part is spawned. A part that wakes up after its root has been
    /// spawned is spawned at once, in <see cref="Awake{T}"/>. A part without a <see cref="Spawnable"/> above it is its own
    /// root: it is spawned in <see cref="Start{T}"/> and despawned in <see cref="OnDestroy{T}"/> if its Start has run.
    /// </summary>
    public static class SpawnableParts
    {
        /// <summary>
        /// Call from the part's Awake, after its own setup: if its root has been spawned already, the part is spawned here.
        /// Returns the root, null if there is none; the part keeps it and passes it to the other calls.
        /// </summary>
        public static Spawnable? Awake<T>(T part) where T : MonoBehaviour, ISpawnablePart
        {
            Spawnable? root = part.GetComponentInParent<Spawnable>(true);
            if(root != null)
                root.RegisterPart(part, part);
            return root;
        }

        /// <summary>Call from the part's Start. Spawns a part that has no root.</summary>
        public static void Start<T>(T part, Spawnable? root) where T : MonoBehaviour, ISpawnablePart
        {
            if(!ReferenceEquals(root, null))
                return;

            // No root to spawn it: the first Start begins its life.
            try { part.OnSpawn(); }
            catch (Exception e) { Debug.LogException(e, part); }
        }

        /// <summary>Call from the part's OnDestroy. Despawns a part destroyed in the middle of its life.</summary>
        public static void OnDestroy<T>(T part, Spawnable? root) where T : MonoBehaviour, ISpawnablePart
        {
            // A root destroyed before the part is still asked: it knows whether it despawned the part.
            if(!ReferenceEquals(root, null))
            {
                root.UnregisterPart(part);
                return;
            }

            // Its own root: spawned in Start, which doesn't come for a part destroyed before it (or disabled until then).
            if(!part.didStart)
                return;

            try { part.OnDespawn(); }
            catch (Exception e) { Debug.LogException(e, part); }
        }

        /// <summary>
        /// The end of the part's life as a token: the <see cref="Spawnable.SpawnCancellationToken"/> of its root, which is new
        /// for each life of a pooled object, or, for a part that is its own root, its destroyCancellationToken.
        /// </summary>
        public static CancellationToken LifeToken(MonoBehaviour part, Spawnable? root)
            => !ReferenceEquals(root, null) ? root.SpawnCancellationToken : part.destroyCancellationToken;

        /// <summary>Whether the part is spawned: its root is and has told it so, or, for a part that is its own root, its Start has run.</summary>
        public static bool IsSpawned(MonoBehaviour part, Spawnable? root)
            => !ReferenceEquals(root, null) ? root.IsPartSpawned(part) : part.didStart;    }
}
