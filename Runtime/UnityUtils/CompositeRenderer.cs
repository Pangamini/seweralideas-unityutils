#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SeweralIdeas.UnityUtils.Drawers;
using UnityEngine;
using UnityEngine.Pool;

namespace SeweralIdeas.UnityUtils
{
    /// <summary>
    /// A set of renderers that are given render methods (materials added as layers, sorting, ...) together.
    /// <para>
    /// Composites make a tree, like the objects they are on: the parent of a composite is the nearest one above it. A render method
    /// added to a composite applies to its own renderers and to those of all the composites below it, as the alpha of a CanvasGroup
    /// does; a composite that joins or leaves a tree takes on or loses the methods of the composites above. A method on a child applies
    /// to the child's subtree only. The renderers themselves belong to one composite (<see cref="FindRenderers"/> gives a renderer to
    /// the nearest one above it): <see cref="Count"/>, the indexer and the enumerator are its own renderers,
    /// <see cref="GetAllRenderers"/> those of the whole subtree.
    /// </para>
    /// <para>
    /// Runs in edit mode too. A render method added there must not change what is saved with the scene (<see cref="AddMaterialMethod"/>
    /// does: it assigns materials).
    /// </para>
    /// </summary>
    [ExecuteAlways]
    public class CompositeRenderer : MonoBehaviour, IEnumerable<Renderer>
    {
        [SerializeField, EditorOnly] private List<Renderer> m_renderers = new();
        private HashSet<IRenderMethod> m_renderMethods = new HashSet<IRenderMethod>();

        // Rebuilt when enabled, not carried over a script reload (the methods can not be)
        [NonSerialized] private CompositeRenderer? _parent;
        [NonSerialized] private List<CompositeRenderer> _children = new();
        [NonSerialized] private bool _awake;
        // m_renderers as the methods were last applied to them, to see what an edit in the inspector changed
        [NonSerialized] private List<Renderer> _applied = new();

        public int Count => m_renderers.Count;
        public Renderer this[int i] => m_renderers[i];

        /// <summary>The nearest composite above this one, or null. Found when this wakes up, and again when it is moved.</summary>
        public CompositeRenderer? Parent => _parent;

        /// <summary>The composites whose nearest composite above is this one.</summary>
        public IReadOnlyList<CompositeRenderer> Children => _children;

        /// <summary>For going through <see cref="Children"/> without allocating (<c>for</c> with <see cref="GetChild"/>).</summary>
        public int ChildCount => _children.Count;
        public CompositeRenderer GetChild(int index) => _children[index];

        /// <summary>Appends the renderers of this composite and of all the composites below it.</summary>
        public void GetAllRenderers(List<Renderer> result)
        {
            result.AddRange(m_renderers);
            foreach (CompositeRenderer child in _children)
                child.GetAllRenderers(result);
        }

        protected virtual void Awake()
        {
            _awake = true;
            FindParent();
        }

        // Awake is not called again after a script reload in edit mode; this is.
        protected virtual void OnEnable()
        {
            _awake = true;
            FindParent();
            _applied.Clear();
            _applied.AddRange(m_renderers);
        }

        // The list may have been edited directly (inspector, undo), past AddRenderer and RemoveRenderer.
        protected virtual void OnValidate()
        {
            if (!_awake)
                return;

            using (ListPool<IRenderMethod>.Get(out var methods))
            {
                GatherMethods(methods);
                foreach (Renderer renderer in _applied)
                {
                    if (renderer != null && !m_renderers.Contains(renderer))
                        foreach (IRenderMethod method in methods)
                            method.DisableOnRenderer(renderer);
                }
                foreach (Renderer renderer in m_renderers)
                {
                    if (renderer != null && !_applied.Contains(renderer))
                        foreach (IRenderMethod method in methods)
                            method.EnableOnRenderer(renderer);
                }
            }
            _applied.Clear();
            _applied.AddRange(m_renderers);
        }

        protected virtual void OnDestroy()
        {
            _awake = false;

            // The children go on under the composite above. The methods of this one stay on its own renderers, which go with it, but not on theirs.
            CompositeRenderer? parent = _parent;
            for (int i = _children.Count - 1; i >= 0; --i)
                _children[i].SetParent(parent);

            if (_parent != null)
            {
                _parent._children.Remove(this);
                _parent = null;
            }
        }

        protected void OnTransformParentChanged()
        {
            if (_awake)
                FindParent();
        }

        private void FindParent()
        {
            Transform above = transform.parent;
            SetParent(above != null ? above.GetComponentInParent<CompositeRenderer>(true) : null);
        }

        private void SetParent(CompositeRenderer? newParent)
        {
            if (_parent == newParent)
                return;

            using (ListPool<IRenderMethod>.Get(out var oldAbove))
            using (ListPool<IRenderMethod>.Get(out var newAbove))
            {
                _parent?.GatherMethods(oldAbove);

                if (_parent != null)
                    _parent._children.Remove(this);
                _parent = newParent;
                if (_parent != null)
                    _parent._children.Add(this);

                _parent?.GatherMethods(newAbove);

                // Only what comes from above changes; what the composites of this subtree have themselves stays.
                foreach (IRenderMethod method in oldAbove)
                {
                    if (!newAbove.Contains(method))
                        ApplyToSubtree(method, false, _parent);
                }
                foreach (IRenderMethod method in newAbove)
                {
                    if (!oldAbove.Contains(method))
                        ApplyToSubtree(method, true, _parent);
                }
            }
        }

        // The methods of this composite and of those above it, each once.
        private void GatherMethods(List<IRenderMethod> result)
        {
            for (CompositeRenderer? node = this; node != null; node = node._parent)
            {
                foreach (IRenderMethod method in node.m_renderMethods)
                {
                    if (!result.Contains(method))
                        result.Add(method);
                }
            }
        }

        // Whether this composite or one above it, up to but not including stop, has the method.
        private bool HasMethodUpTo(IRenderMethod method, CompositeRenderer? stop)
        {
            for (CompositeRenderer? node = this; node != null && node != stop; node = node._parent)
            {
                if (node.m_renderMethods.Contains(method))
                    return true;
            }
            return false;
        }

        // Turns the method on or off on the renderers of this composite and of those below it, except where one of them has it itself
        // between there and stop (not including it): that one keeps it.
        private void ApplyToSubtree(IRenderMethod method, bool enable, CompositeRenderer? stop)
        {
            if (!HasMethodUpTo(method, stop))
            {
                foreach (Renderer renderer in m_renderers)
                {
                    if (enable)
                        method.EnableOnRenderer(renderer);
                    else
                        method.DisableOnRenderer(renderer);
                }
            }

            foreach (CompositeRenderer child in _children)
                child.ApplyToSubtree(method, enable, stop);
        }

        public List<Renderer>.Enumerator GetEnumerator()
        {
            return m_renderers.GetEnumerator();
        }

        public interface IRenderMethod
        {
            void EnableOnRenderer(Renderer renderer);
            void DisableOnRenderer(Renderer renderer);
        }

        private void Reset()
        {
            FindRenderers();
        }

        public void SetRenderers(IList<Renderer> newRenderers)
        {
            using (UnityEngine.Pool.ListPool<Renderer>.Get(out var oldRenderers))
            {
                // copy m_renders to oldRenderers
                oldRenderers.Capacity = m_renderers.Count;
                for (int i = 0; i < m_renderers.Count; ++i)
                    oldRenderers.Add(m_renderers[i]);

                // call RemoveRenderer for every oldRenderer not present int newRenderers
                for (int i= 0; i < oldRenderers.Count; ++i)
                {
                    if (!newRenderers.Contains(oldRenderers[i]))
                        RemoveRenderer(oldRenderers[i]);
                }
            }

            for (int i = 0; i < newRenderers.Count; ++i)
            {
                AddRenderer(newRenderers[i]);
            }
        }

        /// <summary>Applies the method to the renderers of this composite and of all below it (see the class). False if this one has it already.</summary>
        public bool AddRenderMethod(IRenderMethod renderMethod)
        {
            if (m_renderMethods.Contains(renderMethod)) return false;

            // Where a composite above has it, the renderers have it already
            bool inherited = _parent != null && _parent.HasMethodUpTo(renderMethod, null);
            m_renderMethods.Add(renderMethod);
            if (!inherited)
                ApplyToSubtree(renderMethod, true, this);
            return true;
        }

        /// <summary>Takes the method off the renderers of this composite and of all below it, except where a composite above or below has it too.</summary>
        public bool RemoveRenderMethod(IRenderMethod renderMethod)
        {
            if (!m_renderMethods.Remove(renderMethod)) return false;

            bool inherited = _parent != null && _parent.HasMethodUpTo(renderMethod, null);
            if (!inherited)
                ApplyToSubtree(renderMethod, false, this);
            return true;
        }

        /// <summary>Adds the renderer to this composite, with the methods of this one and of those above.</summary>
        public bool AddRenderer(Renderer renderer)
        {
            if (m_renderers.Contains(renderer)) return false;
            m_renderers.Add(renderer);
            _applied.Add(renderer);
            using (ListPool<IRenderMethod>.Get(out var methods))
            {
                GatherMethods(methods);
                foreach (var renderMethod in methods)
                    renderMethod.EnableOnRenderer(renderer);
            }
            return true;
        }

        public bool RemoveRenderer(Renderer renderer)
        {
            if (!m_renderers.Remove(renderer)) return false;
            _applied.Remove(renderer);
            using (ListPool<IRenderMethod>.Get(out var methods))
            {
                GatherMethods(methods);
                foreach (var renderMethod in methods)
                    renderMethod.DisableOnRenderer(renderer);
            }
            return true;
        }

        IEnumerator<Renderer> IEnumerable<Renderer>.GetEnumerator()
        {
            return ((IEnumerable<Renderer>)m_renderers).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return ((IEnumerable<Renderer>)m_renderers).GetEnumerator();
        }

        public void RenderMeshRenderers(Material material)
        {
            using (MaterialPropertyPool.Get(out var block))
            {
                foreach (var renderer in m_renderers)
                {
                    var meshRenderer = renderer as MeshRenderer;
                    if (!meshRenderer)
                        continue;

                    var filter = meshRenderer.GetComponent<MeshFilter>();
                    var mesh = filter.sharedMesh;
                    var matrix = meshRenderer.transform.localToWorldMatrix;
                    var layer = renderer.gameObject.layer;
                    renderer.GetPropertyBlock(block);
                    for (int i = 0; i < mesh.subMeshCount; ++i)
                        Graphics.DrawMesh(mesh, matrix, material, layer, null, i, block);
                }
            }
        }

        /// <summary>
        /// Adds a material to the renderers, as a layer: after the materials the renderer had, and in the order of
        /// <see cref="Priority"/> among the layers added by other methods (a lower priority first; layers of the same priority
        /// in the order they were added). Materials are drawn in the order of the renderer's list, so a layer is drawn after
        /// the layers with a lower priority, whenever they are added. Layers can be added and removed in any order.
        /// </summary>
        public class AddMaterialMethod : IRenderMethod
        {
            /// <param name="renderingLayers">
            /// Only the renderers that are on at least one of these rendering layers get the material; the others are left alone,
            /// though they may be in the composite. All layers by default.
            /// </param>
            public AddMaterialMethod(Material material, int priority = 0, uint renderingLayers = ~0u)
            {
                Material = material;
                Priority = priority;
                RenderingLayers = renderingLayers;
            }

            public Material Material { get; private set; }
            public int Priority { get; private set; }
            public uint RenderingLayers { get; private set; }

            // The layers on each renderer, in the order of the list they make at its end. Kept apart from the renderer, so that
            // its own materials stay what they were, whatever the layers are.
            private static readonly ConditionalWeakTable<Renderer, List<AddMaterialMethod>> s_layers = new();

            // Checked when the renderer joins, not later: a change of its rendering layers while the method is on is not seen.
            // Disabling needs no check, as a renderer that was skipped has no layer of ours to take off.
            void IRenderMethod.EnableOnRenderer(Renderer rend)
            {
                if ((rend.renderingLayerMask & RenderingLayers) != 0)
                    AddLayer(rend);
            }

            void IRenderMethod.DisableOnRenderer(Renderer rend) => RemoveLayer(rend);

            private void AddLayer(Renderer renderer)
            {
                var layers = s_layers.GetOrCreateValue(renderer);
                using (ListPool<Material>.Get(out var materials))
                {
                    renderer.GetSharedMaterials(materials);
                    TakeLayersOff(materials, layers);

                    int index = layers.Count; // after the last layer that has a priority not greater than ours
                    while (index > 0 && layers[index - 1].Priority > Priority)
                        --index;
                    layers.Insert(index, this);

                    PutLayersOn(renderer, materials, layers);
                }
            }

            private void RemoveLayer(Renderer renderer)
            {
                if (renderer == null || !s_layers.TryGetValue(renderer, out var layers)) // (a destroyed one has nothing to take off)
                    return;

                using (ListPool<Material>.Get(out var materials))
                {
                    renderer.GetSharedMaterials(materials);
                    TakeLayersOff(materials, layers);

                    if (!layers.Remove(this))
                        return;

                    PutLayersOn(renderer, materials, layers);
                }
            }

            // What is left is the materials the renderer had. The layers are at the end, but are looked for from there instead
            // of cut off, as the renderer's materials may also have been set by someone else since.
            private static void TakeLayersOff(List<Material> materials, List<AddMaterialMethod> layers)
            {
                for (int i = layers.Count - 1; i >= 0; --i)
                {
                    int index = materials.LastIndexOf(layers[i].Material);
                    if (index >= 0)
                        materials.RemoveAt(index);
                }
            }

            private static void PutLayersOn(Renderer renderer, List<Material> materials, List<AddMaterialMethod> layers)
            {
                foreach (var layer in layers)
                    materials.Add(layer.Material);
                renderer.SetSharedMaterials(materials);
            }
        }

        [ContextMenu("Find Renderers")]
        public void FindRenderers()
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(this, "Find Renderers");
#endif
            using (ListPool<Renderer>.Get(out var renderers))
            {
                GetComponentsInChildren(renderers);
                for (int i = 0; i < renderers.Count;)
                {
                    var renderer = renderers[i];
                    if (renderer.GetComponentInParent<CompositeRenderer>() != this)
                    {
                        renderers[i] = renderers[^1];
                        renderers.RemoveAt(renderers.Count - 1);
                        continue;
                    }

                    ++i;
                }

                SetRenderers(renderers);
            }
        }

    }
}