using System;
using UnityEngine;
namespace ClimbUp.Tutorial
{
    [Serializable]
    public sealed class ShowUIAction : TutorialAction
    {
        [Tooltip("Какие ранее скрытые элементы вернуть. Не снимает BlockInputAction.")]
        public TutorialUIElements elements = TutorialUIElements.Gameplay;
        public override void Enter() => TutorialUIVisibility.Instance?.Show(elements);
    }
}
