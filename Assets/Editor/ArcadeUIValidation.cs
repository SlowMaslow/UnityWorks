using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Validate assets and the menu in the isolated UIReview scene, without buying or saving progress.</summary>
public static class ArcadeUIValidation
{
    public static void ValidateStarStates()
    {
        var keys = new LevelConfig.StarTask { type = LevelConfig.StarTaskType.CollectAllArtifacts };
        var timer = new LevelConfig.StarTask { type = LevelConfig.StarTaskType.BeatTime, timeThreshold = 40 };
        var finish = new LevelConfig.StarTask { type = LevelConfig.StarTaskType.Complete };
        if (StarHUDController.Evaluate(keys, 0, 2, 3, 5) != StarHUDController.State.Pending
            || StarHUDController.Evaluate(keys, 0, 3, 3, 5) != StarHUDController.State.Ready
            || StarHUDController.Evaluate(keys, 0, 0, 0, 5) != StarHUDController.State.Pending
            || StarHUDController.Evaluate(timer, 0, 0, 3, 40) != StarHUDController.State.Pending
            || StarHUDController.Evaluate(timer, 0, 0, 3, 40.01f) != StarHUDController.State.Missed
            || StarHUDController.Evaluate(timer, 1 << (int)timer.type, 0, 3, 99) != StarHUDController.State.Earned
            || StarHUDController.Evaluate(finish, 0, 3, 3, 5) != StarHUDController.State.Pending)
            throw new Exception("Star HUD task-state regression");
        Debug.Log("Star HUD: saved reward, unsaved keys, empty level and exact time boundary passed.");
    }
    [MenuItem("ClimbUp/UI/Validate prefab references")]
    public static void ValidateAssets()
    {
        ValidateTranslations();
        int count=0;
        foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Prefabs/UI"}))
        {
            var path=AssetDatabase.GUIDToAssetPath(guid);
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach(var component in root.GetComponentsInChildren<Component>(true))
            {
                if(component==null) throw new Exception("Missing script in "+path);
                var so=new SerializedObject(component);var iterator=so.GetIterator();
                while(iterator.NextVisible(true))
                    if(iterator.propertyType==SerializedPropertyType.ObjectReference && iterator.objectReferenceValue==null && iterator.objectReferenceInstanceIDValue!=0)
                        throw new Exception("Broken reference: "+path+" / "+component.name+" / "+iterator.propertyPath);
            }
            count++;
        }
        Debug.Log("UI: "+count+" prefabs checked; no missing scripts or broken references.");
    }

    static void ValidateTranslations()
    {
        void Check(string id, string en, string ru)
        {
            if (string.IsNullOrWhiteSpace(en) || string.IsNullOrWhiteSpace(ru))
                throw new Exception("Missing EN/RU translation: " + id);
        }

        foreach (var item in SkinAccessoryDatabase.Instance.accessories)
            Check(item.accessoryId, item.englishName, item.displayName);
        foreach (var world in WorldCatalog.Instance.worlds)
            Check(world.title, world.englishTitle, world.title);
        var tutorial = Resources.Load<ClimbUp.Tutorial.TutorialSequence>("Tutorials/DefaultTutorial");
        foreach (var step in tutorial.steps)
        {
            if (!string.IsNullOrEmpty(step.hintText) || !string.IsNullOrEmpty(step.hintRu))
                Check("Tutorial hint " + step.hintText, step.hintText, step.hintRu);
            if (!string.IsNullOrEmpty(step.subText) || !string.IsNullOrEmpty(step.subRu))
                Check("Tutorial subtitle " + step.subText, step.subText, step.subRu);
        }
        var loading = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/BotLoading.prefab").GetComponent<BotLoadingView>();
        if (loading.englishTips.Length != loading.gameplayTips.Length)
            throw new Exception("Loading tips: EN/RU count mismatch");
        for (int i = 0; i < loading.gameplayTips.Length; i++)
            Check("Loading tip " + i, loading.englishTips[i], loading.gameplayTips[i]);
        foreach (var name in new[] { "MenuUI", "GameUI" })
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/" + name + ".prefab");
            foreach (var label in root.GetComponentsInChildren<LocalizedLabel>(true))
                Check(name + "/" + label.name, label.english, label.russian);
        }
    }
    public static void ValidateMenu()
    {
        if(!Application.isPlaying) throw new Exception("Run in the UIReview scene in Play Mode");
        var menu=UnityEngine.Object.FindFirstObjectByType<MenuView>();
        if(menu==null) throw new Exception("No MenuView");
        int coins=SaveSystem.Coins;
        var slots=(SkinAccessorySlot[])Enum.GetValues(typeof(SkinAccessorySlot));
        var selected=slots.Select(SaveSystem.GetSelectedAccessory).ToArray();
        menu.play.onClick.Invoke();
        var cards=UnityEngine.Object.FindObjectsByType<LevelCardView>(FindObjectsSortMode.None);
        var catalog=WorldCatalog.Instance;
        var world=catalog.worlds[catalog.IndexFor(LevelLoader.PendingLevel)];
        if(world.fullVersionOnly)
        {
            if(cards.Length!=0) throw new Exception("Preview exposes playable cards");
            menu.levels.ChangeWorld(-catalog.worlds.Length);
            world=catalog.worlds[0];
            cards=UnityEngine.Object.FindObjectsByType<LevelCardView>(FindObjectsSortMode.None);
        }
        if(cards.Length!=world.levelCount) throw new Exception("Wrong level card count");
        foreach(var card in cards)
        {
            int level=world.firstLevel+int.Parse(card.number.text)-1;
            if(card.button.interactable!=(level<=SaveSystem.LastLevel)) throw new Exception("Incorrect level lock");
        }
        cards.First(c=>c.button.interactable).button.onClick.Invoke();
        var detail=UnityEngine.Object.FindFirstObjectByType<LevelDetailView>();
        if(detail==null || detail.taskContainer.childCount==0) throw new Exception("No detail tasks");
        detail.closeButton.onClick.Invoke();menu.levels.Hide();
        menu.wardrobe.onClick.Invoke();
        foreach(var slot in slots)
        {
            menu.skins.SelectSlot(slot);
            var so=new SerializedObject(menu.skins);
            var content=(Transform)so.FindProperty("cardContainer").objectReferenceValue;
            var active=content.GetComponentsInChildren<SkinCardView>().Where(v=>v.gameObject.activeSelf).ToArray();
            if(active.Length!=1+SkinAccessoryDatabase.Instance.GetSlot(slot).Length) throw new Exception("Wrong wardrobe count: "+slot);
            if(active.Any(v=>v.preview.sprite==null)) throw new Exception("Missing wardrobe preview: "+slot);
        }
        menu.skins.Close();menu.collection.onClick.Invoke();
        var collection=UnityEngine.Object.FindFirstObjectByType<CollectionView>();
        if(collection==null || collection.grid.transform.childCount==0) throw new Exception("Collection did not open");
        collection.closeButton.onClick.Invoke();
        if(SaveSystem.Coins!=coins || !slots.Select(SaveSystem.GetSelectedAccessory).SequenceEqual(selected)) throw new Exception("UI navigation modified player state");
        Debug.Log("UI: menu buttons, level locks, detail, six wardrobe slots and collection passed; coins and outfit unchanged.");
    }
}
