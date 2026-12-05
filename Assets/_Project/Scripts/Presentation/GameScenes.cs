using UnityEngine.SceneManagement;

namespace NinjaRealm.Presentation
{
    /// <summary>The game's scenes, by name, and moving between them.</summary>
    public static class GameScenes
    {
        public const string Village = "Village";
        public const string Battle = "Battle";

        /// <summary>
        /// Set by the battle scene when it goes back to the village from a Boss Arena fight, so
        /// the village opens the arena again. The village reads it once and clears it.
        /// </summary>
        public static bool ReturnToBossArena { get; set; }

        public static string PathOf(string scene) => $"Assets/Scenes/{scene}.unity";

        /// <summary>True when the scene is in the build settings, so it can be loaded.</summary>
        public static bool CanLoad(string scene) => SceneUtility.GetBuildIndexByScenePath(PathOf(scene)) >= 0;

        /// <summary>Loads a scene in place of the current one. The save stays loaded (<see cref="GameProfile"/>).</summary>
        public static bool Load(string scene)
        {
            if (!CanLoad(scene)) return false;
            SceneManager.LoadScene(scene);
            return true;
        }
    }
}
