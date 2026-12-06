#nullable enable
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Pool;

namespace SeweralIdeas.UnityUtils
{
    /// <summary>
    /// Shows what a <see cref="CompositeRenderer"/> reaches besides its own renderers: the composite above it, and the renderers of the
    /// composites below it, which get its render methods too. Found from the objects, so it also works outside play mode.
    /// </summary>
    [CustomEditor(typeof(CompositeRenderer), true)]
    [CanEditMultipleObjects]
    public class CompositeRendererEditor : UnityEditor.Editor
    {
        private bool _showInherited = true;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            if(targets.Length != 1)
                return;

            var composite = (CompositeRenderer)target;

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Parent", FindParent(composite), typeof(CompositeRenderer), true);

            using (ListPool<CompositeRenderer>.Get(out var children))
            {
                FindChildren(composite, children);

                int total = 0;
                foreach(CompositeRenderer child in children)
                    total += child.Count;

                _showInherited = EditorGUILayout.Foldout(_showInherited, $"Inherited renderers ({total} in {children.Count} below)", true);
                if(!_showInherited)
                    return;

                if(children.Count == 0)
                {
                    EditorGUILayout.LabelField("No composites below.", EditorStyles.miniLabel);
                    return;
                }

                using (new EditorGUI.DisabledScope(true))
                using (new EditorGUI.IndentLevelScope())
                {
                    foreach(CompositeRenderer child in children)
                    {
                        EditorGUILayout.ObjectField(child, typeof(CompositeRenderer), true);
                        using (new EditorGUI.IndentLevelScope())
                        {
                            for(int i = 0; i < child.Count; i++)
                                EditorGUILayout.ObjectField(child[i], typeof(Renderer), true);
                        }
                    }
                }
            }
        }

        // The nearest composite above, as it is in play (CompositeRenderer.Parent)
        private static CompositeRenderer? FindParent(CompositeRenderer composite)
        {
            Transform above = composite.transform.parent;
            return above != null ? above.GetComponentInParent<CompositeRenderer>(true) : null;
        }

        // The composites below, nearest first: those whose parent is this one, then theirs.
        private static void FindChildren(CompositeRenderer composite, List<CompositeRenderer> result)
        {
            using (ListPool<CompositeRenderer>.Get(out var all))
            {
                composite.GetComponentsInChildren(true, all);
                foreach(CompositeRenderer other in all)
                {
                    if(other != composite && IsBelow(other, composite))
                        result.Add(other);
                }
            }
        }

        private static bool IsBelow(CompositeRenderer other, CompositeRenderer composite)
        {
            for(CompositeRenderer? above = FindParent(other); above != null; above = FindParent(above))
            {
                if(above == composite)
                    return true;
            }
            return false;
        }
    }
}
