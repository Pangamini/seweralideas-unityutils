#nullable enable
using System.Threading;
using UnityEngine;

namespace SeweralIdeas.ObjectPooling
{
    /// <summary>
    /// A part of a <see cref="Spawnable"/> object: it is spawned and despawned by its root, the nearest
    /// <see cref="Spawnable"/> at or above it, and not by being enabled or disabled. The root spawns first and despawns
    /// last. A part that wakes up after its root has been spawned is spawned right after its Awake.
    ///
    /// A part without a <see cref="Spawnable"/> above it is its own root: it is spawned on its first Start, as a
    /// Spawnable that nobody spawned is, and despawned when it is destroyed.
    ///
    /// A component that has another base class can be a part too, through <see cref="ISpawnablePart"/> and
    /// <see cref="SpawnableParts"/>; this class is a thin wrapper around them.
    /// </summary>
    public abstract class SpawnablePart : MonoBehaviour, ISpawnablePart
    {
        private Spawnable? _root;

        /// <summary>The nearest <see cref="Spawnable"/> at or above the part, or null if there is none and the part spawns itself.</summary>
        public Spawnable? Root => _root;

        /// <summary>
        /// The end of the part's life as a token: the <see cref="Spawnable.SpawnCancellationToken"/> of its root, which is new
        /// for each life of a pooled object, or, for a part that is its own root, its destroyCancellationToken. Unlike
        /// <see cref="Spawnable.GetLifeToken"/>, it finds a root that is above the part and not on its own object.
        /// </summary>
        public CancellationToken LifeToken => SpawnableParts.LifeToken(this, _root);

        /// <summary>Whether the part is spawned, i.e. its root is and it has been told so.</summary>
        public bool Spawned => SpawnableParts.IsSpawned(this, _root);

        protected void Awake()
        {
            OnAwake(); // Root is not known yet
            _root = SpawnableParts.Awake(this);
        }

        protected void Start()
        {
            SpawnableParts.Start(this, _root);
            OnStart();
        }

        protected void OnDestroy()
        {
            SpawnableParts.OnDestroy(this, _root);
            OnDestroyed();
        }

        protected virtual void OnAwake() { }
        /// <summary>Called from Start, after the part has been spawned if it had no root to do it: everything has woken up by now.</summary>
        protected virtual void OnStart() { }
        protected virtual void OnSpawn() { }
        protected virtual void OnDespawn() { }
        protected virtual void OnDestroyed() { }

        void ISpawnablePart.OnSpawn() => OnSpawn();
        void ISpawnablePart.OnDespawn() => OnDespawn();
    }
}
