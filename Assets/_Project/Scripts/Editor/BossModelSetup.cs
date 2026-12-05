using System.Collections.Generic;
using NinjaRealm.Core.Definitions;
using NinjaRealm.Core.Prototype;
using UnityEditor;
using UnityEngine;

namespace NinjaRealm.Editor
{
    /// <summary>
    /// Puts the Meshy boss models into fights. Makes a prefab for every boss with a model at
    /// Bosses/Name/Name.fbx and sets it as that boss's model. A rigged model (the troll) gets the
    /// shared ninja animator controller, since Meshy rigs share one humanoid skeleton; the others
    /// have no animator and move in code (<c>UnitView.IsProcedural</c>).
    /// </summary>
    public static class BossModelSetup
    {
        [MenuItem("Ninja Realm/Art/Set Up Boss Models")]
        public static void SetUp()
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(NinjaModelSetup.ControllerPath);

            var linked = new List<string>();
            var withoutModel = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(BossDefinition)))
            {
                var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (boss == null) continue;

                var prefab = BuildPrefab(boss, controller, out var animated);
                if (prefab == null)
                {
                    withoutModel.Add(boss.DisplayName);
                    continue;
                }

                using (var serialized = new SerializedObject(boss))
                {
                    serialized.FindProperty("modelPrefab").objectReferenceValue = prefab;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                EditorUtility.SetDirty(boss);
                linked.Add(boss.DisplayName + (animated ? " (animated)" : " (procedural)"));
            }

            AssetDatabase.SaveAssets();

            linked.Sort(System.StringComparer.Ordinal);
            withoutModel.Sort(System.StringComparer.Ordinal);
            Debug.Log($"[Meshy] Boss models set for {linked.Count}: {string.Join(", ", linked)}." +
                      (withoutModel.Count > 0 ? $" No model yet for {string.Join(", ", withoutModel)}." : ""));
        }

        /// <summary>Bosses/Name/Name.fbx for a boss, named like its content asset.</summary>
        public static string ModelPath(BossDefinition boss)
        {
            var name = PrototypeContent.FileName(boss.DisplayName);
            return $"{MeshyArtImporter.BossesRoot}/{name}/{name}.fbx";
        }

        static GameObject BuildPrefab(BossDefinition boss, RuntimeAnimatorController controller, out bool animated)
        {
            animated = false;
            var modelPath = ModelPath(boss);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return null;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var animator = instance.GetComponent<Animator>();
                if (animator != null)
                {
                    animated = controller != null && animator.avatar != null && animator.avatar.isValid;
                    if (animated)
                    {
                        animator.runtimeAnimatorController = controller;
                        animator.applyRootMotion = false;
                        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                    else
                    {
                        Object.DestroyImmediate(animator);
                    }
                }

                var prefabPath = System.IO.Path.ChangeExtension(modelPath, ".prefab");
                return PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
