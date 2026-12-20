using System;
using System.IO;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A serializable reference to a scene. In the Editor it is picked as a scene asset (plain object
    /// field); the scene's path is stored next to it so it can be loaded at runtime, where SceneAsset
    /// doesn't exist. The path is refreshed from the asset whenever it is serialized (so a renamed or
    /// moved scene stays in sync).
    /// </summary>
    [Serializable]
    public class SceneReference : ISerializationCallbackReceiver
    {
#if UNITY_EDITOR
        [SerializeField] private UnityEditor.SceneAsset sceneAsset;
#endif
        [SerializeField] private string scenePath = "";

        public SceneReference() { }

        /// <summary>Reference by project path, e.g. "Assets/Scenes/Level01.unity".</summary>
        public SceneReference(string path)
        {
            scenePath = path ?? "";
#if UNITY_EDITOR
            sceneAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(scenePath);
#endif
        }

        /// <summary>Project path of the scene ("" if none).</summary>
        public string ScenePath => scenePath ?? "";

        /// <summary>The scene's name (file name without extension; "" if none).</summary>
        public string SceneName => IsEmpty ? "" : Path.GetFileNameWithoutExtension(scenePath);

        public bool IsEmpty => string.IsNullOrEmpty(scenePath);

        /// <summary>True if the scene is in the build list (only those can be loaded).</summary>
        public bool IsInBuild => !IsEmpty &&
                                 UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(scenePath) >= 0;

        public void OnBeforeSerialize()
        {
#if UNITY_EDITOR
            if (sceneAsset != null)
                scenePath = UnityEditor.AssetDatabase.GetAssetPath(sceneAsset);
#endif
        }

        public void OnAfterDeserialize() { }

#if UNITY_EDITOR
        /// <summary>Shows the reference as a plain scene-asset object field and keeps the path in sync.</summary>
        [UnityEditor.CustomPropertyDrawer(typeof(SceneReference))]
        private class Drawer : UnityEditor.PropertyDrawer
        {
            public override void OnGUI(Rect position, UnityEditor.SerializedProperty property, GUIContent label)
            {
                var asset = property.FindPropertyRelative(nameof(sceneAsset));
                var path = property.FindPropertyRelative(nameof(scenePath));
                UnityEditor.EditorGUI.BeginProperty(position, label, property);
                UnityEditor.EditorGUI.BeginChangeCheck();
                var picked = UnityEditor.EditorGUI.ObjectField(position, label, asset.objectReferenceValue,
                    typeof(UnityEditor.SceneAsset), false);
                if (UnityEditor.EditorGUI.EndChangeCheck())
                {
                    asset.objectReferenceValue = picked;
                    path.stringValue = picked != null ? UnityEditor.AssetDatabase.GetAssetPath(picked) : "";
                }
                UnityEditor.EditorGUI.EndProperty();
            }

            public override float GetPropertyHeight(UnityEditor.SerializedProperty property, GUIContent label)
            {
                return UnityEditor.EditorGUIUtility.singleLineHeight;
            }
        }
#endif
    }
}
