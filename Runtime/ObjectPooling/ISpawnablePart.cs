#nullable enable

namespace SeweralIdeas.ObjectPooling
{
    /// <summary>
    /// A part of a <see cref="Spawnable"/> object, for a component that can't derive from <see cref="SpawnablePart"/>
    /// (it already has another base class). It keeps its root and forwards three Unity messages to
    /// <see cref="SpawnableParts"/>, which do what <see cref="SpawnablePart"/> does and call these methods. Implement them
    /// explicitly, so that nothing else calls them:
    /// <code>
    /// public class Foo : SomeBase, ISpawnablePart
    /// {
    ///     private Spawnable? _root;
    ///
    ///     protected void Awake()     { /* own setup */ _root = SpawnableParts.Awake(this); } // last: it may spawn the part at once
    ///     protected void Start()     => SpawnableParts.Start(this, _root);
    ///     protected void OnDestroy() => SpawnableParts.OnDestroy(this, _root);
    ///
    ///     void ISpawnablePart.OnSpawn()   { ... }
    ///     void ISpawnablePart.OnDespawn() { ... }
    /// }
    /// </code>
    /// </summary>
    public interface ISpawnablePart
    {
        /// <summary>The life begins. Runs after the root's OnSpawn.</summary>
        void OnSpawn();

        /// <summary>The life is over. Runs before the root's OnDespawn.</summary>
        void OnDespawn();
    }
}
