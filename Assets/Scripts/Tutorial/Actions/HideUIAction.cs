using System;
using UnityEngine;
namespace ClimbUp.Tutorial
{
    [Serializable]
    public sealed class HideUIAction : TutorialAction
    {
        [Tooltip("Что скрыть. Состояние сохраняется между шагами до ShowUIAction или завершения туториала.")]
        public TutorialUIElements elements = TutorialUIElements.Gameplay;
        public override void Enter() => TutorialUIVisibility.Instance?.Hide(elements);
    }
}
