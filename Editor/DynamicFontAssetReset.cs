#if UNITY_TEXTMESHPRO
#nullable enable
using TMPro;
using UnityEditor;
using UnityEngine.TextCore.LowLevel;

namespace SeweralIdeas.UnityUtils.Editor
{
    /// <summary>
    /// Dynamic TMP font assets get glyphs added to the asset itself while the editor renders text,
    /// which dirties the .asset (and its atlas texture) in version control. This clears their
    /// runtime-populated data when leaving play mode and right before assets are saved,
    /// so the committed state stays stable (empty atlas).
    /// Can be disabled in Project Settings > SeweralIdeas.UnityUtils. Only compiled when TextMesh Pro
    /// is present (com.unity.textmeshpro, or com.unity.ugui 2.0+ where it is built in).
    /// </summary>
    [InitializeOnLoad]
    static class DynamicFontAssetReset
    {
        static DynamicFontAssetReset()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                ClearAll();
        }

        class SaveProcessor : AssetModificationProcessor
        {
            static string[] OnWillSaveAssets(string[] paths)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    ClearAll();
                return paths;
            }
        }

        static void ClearAll()
        {
            if (!UnityUtilsSettings.IsDynamicFontAssetResetEnabled)
                return;

            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
                    continue;
                if (font.glyphTable.Count == 0 && font.characterTable.Count == 0)
                    continue;

                font.ClearFontAssetData(true);
                EditorUtility.SetDirty(font);
            }
        }
    }
}
#endif
