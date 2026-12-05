using System.Collections;
using TMPro;
using UnityEngine;
using TagGame.Gameplay;
using MG = TagGame.Multiplayer.MultiplayerGame;

namespace TagGame.UI
{
    /// <summary>Which build this is. Beta until the big project is done, then the first stable release is 1.0.0.</summary>
    public static class GameVersion
    {
        public const string Number = "1.0.0";
        public const string Channel = "";         // "Beta" while testing; "" for a stable release
        public static bool IsBeta => Channel.Length > 0;
        public static string Label => IsBeta ? Channel.ToUpperInvariant() + " v" + Number : "v" + Number;
    }

    /// <summary>Shows "Tag Game BETA v0.9.0" in the corner of the title screen.</summary>
    public class VersionLabel : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<VersionLabel>() != null) return;
            if (FindFirstObjectByType<PlayerController>() == null) return;
            new GameObject("VersionLabel").AddComponent<VersionLabel>();
        }

        private IEnumerator Start()
        {
            yield return null;
            var flow = FindFirstObjectByType<GameFlowUI>();
            if (flow == null || flow.StartPanel == null) yield break;
            var t = MG.MakeText(flow.StartPanel.transform, "Tag Game  " + GameVersion.Label, 22, new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(420f, 34f));
            t.alignment = TextAlignmentOptions.BottomLeft;
            t.color = GameVersion.IsBeta ? new Color(1f, 0.45f, 0.65f, 0.9f) : new Color(1f, 1f, 1f, 0.7f);
        }
    }
}
