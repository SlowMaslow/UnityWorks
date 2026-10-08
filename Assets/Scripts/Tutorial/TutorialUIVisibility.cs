using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClimbUp.Tutorial
{
    [Flags]
    public enum TutorialUIElements
    {
        None = 0, HUD = 1, Stars = 2, Tasks = 4, Hint = 8, Highlights = 16, DebugControls = 32,
        Gameplay = HUD | Stars | Tasks,
        All = Gameplay | Hint | Highlights | DebugControls
    }

    /// <summary>Persistent visibility overrides for one tutorial; never disables UI logic.</summary>
    public sealed class TutorialUIVisibility : MonoBehaviour
    {
        [SerializeField] private GameObject hud, stars, tasks, debugControls;
        public static TutorialUIVisibility Instance { get; private set; }
        private GameObject hint, highlights;
        private readonly Dictionary<CanvasGroup, Snapshot> originals = new();
        private struct Snapshot
        {
            public float alpha;
            public bool interactable, blocksRaycasts;
        }
        void Awake() => Instance = this;
        void OnDestroy()
        {
            RestoreAll();
            if (Instance == this) Instance = null;
        }
        public void BindTutorial(GameObject panel, GameObject rings)
        {
            RestoreAll();
            hint = panel; highlights = rings;
        }
        public void Hide(TutorialUIElements elements) => Apply(elements, true);
        public void Show(TutorialUIElements elements) => Apply(elements, false);
        private void Apply(TutorialUIElements elements, bool hidden)
        {
            ApplyTo(hud, elements, TutorialUIElements.HUD, hidden);
            ApplyTo(stars, elements, TutorialUIElements.Stars, hidden);
            ApplyTo(tasks, elements, TutorialUIElements.Tasks, hidden);
            ApplyTo(hint, elements, TutorialUIElements.Hint, hidden);
            ApplyTo(highlights, elements, TutorialUIElements.Highlights, hidden);
            ApplyTo(debugControls, elements, TutorialUIElements.DebugControls, hidden);
        }
        private void ApplyTo(GameObject target, TutorialUIElements selected, TutorialUIElements flag, bool hidden)
        {
            if (target == null || (selected & flag) == 0) return;
            var group = target.GetComponent<CanvasGroup>();
            if (group == null)
            {
                if (!hidden) return;
                group = target.AddComponent<CanvasGroup>();
            }
            if (!originals.TryGetValue(group, out var original))
            {
                if (!hidden) return;
                original = new Snapshot { alpha = group.alpha, interactable = group.interactable, blocksRaycasts = group.blocksRaycasts };
                originals.Add(group, original);
            }
            if (hidden) { group.alpha = 0; group.interactable = false; group.blocksRaycasts = false; }
            else Restore(group, original);
        }
        private static void Restore(CanvasGroup group, Snapshot original)
        {
            if (group == null) return;
            group.alpha = original.alpha;
            group.interactable = original.interactable;
            group.blocksRaycasts = original.blocksRaycasts;
        }
        public void RestoreAll()
        {
            foreach (var pair in originals) Restore(pair.Key, pair.Value);
            originals.Clear();
        }
    }
}
