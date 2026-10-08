using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class WardrobeShopValidation
{
    [MenuItem("ClimbUp/Skins/Validate Wardrobe Purchases")]
    public static void ValidatePurchases()
    {
        var slots=Enum.GetValues(typeof(SkinAccessorySlot)).Cast<SkinAccessorySlot>().ToArray();
        var oldSlots=slots.Select(s=>(slot:s,has:PlayerPrefs.HasKey("AccessorySlot_"+s),value:SaveSystem.GetSelectedAccessory(s))).ToArray();
        bool hadCoins=PlayerPrefs.HasKey("Coins");int oldCoins=SaveSystem.Coins;
        var item=UnityEngine.Object.Instantiate(SkinAccessoryDatabase.Instance.GetSlot(SkinAccessorySlot.Headwear)[0]);
        item.accessoryId="__wardrobe_validation_paid";item.price=100;
        string unlockKey="AccessoryUnlocked_"+item.accessoryId;
        bool hadUnlock=PlayerPrefs.HasKey(unlockKey);int oldUnlock=PlayerPrefs.GetInt(unlockKey);
        GameObject instance=null;
        try
        {
            PlayerPrefs.DeleteKey(unlockKey);
            SaveSystem.Coins=150;
            Require(AccessoryShop.TrySelect(item,out _),"Initial purchase failed");
            Require(SaveSystem.Coins==50 && SaveSystem.IsAccessoryUnlocked(item.accessoryId),"Purchase charge/ownership failed");
            Require(AccessoryShop.TrySelect(item,out _) && SaveSystem.Coins==50,"Owned item charged twice");
            PlayerPrefs.DeleteKey(unlockKey);
            string selection=SaveSystem.GetSelectedAccessory(SkinAccessorySlot.Headwear);
            Require(!AccessoryShop.TrySelect(item,out _) && SaveSystem.Coins==50 &&
                SaveSystem.GetSelectedAccessory(SkinAccessorySlot.Headwear)==selection,"Insufficient-funds purchase changed state");
            var database=SkinAccessoryDatabase.Instance;
            foreach(var slot in slots)
            {
                var free=database.GetSlot(slot).FirstOrDefault(a=>a.price==0);
                if(free==null) AccessoryShop.Clear(slot);
                else Require(AccessoryShop.TrySelect(free,out _),"Free selection failed");
            }
            var saved=slots.Select(SaveSystem.GetSelectedAccessory).ToArray();
            AccessoryShop.Clear(SkinAccessorySlot.Headwear);
            Require(SaveSystem.GetSelectedAccessory(SkinAccessorySlot.Headwear)=="","Empty slot was not saved");
            for(int i=1;i<slots.Length;i++) Require(SaveSystem.GetSelectedAccessory(slots[i])==saved[i],"Clearing one slot affected another");
            instance=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Skins/Skin01/Skin01.prefab"));
            var wardrobe=instance.GetComponent<SkinWardrobe>();wardrobe.ApplySavedLoadout();
            Require(wardrobe.GetEquipped(SkinAccessorySlot.Headwear)==null,"New character ignored empty slot");
            for(int i=1;i<slots.Length;i++) Require((wardrobe.GetEquipped(slots[i])?.accessoryId ?? "")==saved[i],"New character did not restore outfit");
            int transforms=instance.GetComponentsInChildren<Transform>().Length;
            for(int i=0;i<10;i++)
            {
                var hats=database.GetSlot(SkinAccessorySlot.Headwear);
                wardrobe.Equip(hats[i%hats.Length]);
                wardrobe.Unequip(SkinAccessorySlot.Headwear);
            }
            Require(instance.GetComponentsInChildren<Transform>().Length==transforms,"Switching items duplicated slots/bones");
            Directory.CreateDirectory("Temp/SkinWork/Unity");
            File.WriteAllText("Temp/SkinWork/Unity/shop-validation.json","{\"purchaseOnce\":true,\"insufficientFunds\":true,\"independentSlots\":true,\"emptySlotSaved\":true,\"newCharacterRestoresOutfit\":true,\"stableSlotObjects\":true}");
            Debug.Log("[Wardrobe] Purchase, save and independent-slot checks passed.");
        }
        finally
        {
            if(instance!=null) UnityEngine.Object.DestroyImmediate(instance);
            UnityEngine.Object.DestroyImmediate(item);
            if(hadCoins) PlayerPrefs.SetInt("Coins",oldCoins); else PlayerPrefs.DeleteKey("Coins");
            if(hadUnlock) PlayerPrefs.SetInt(unlockKey,oldUnlock); else PlayerPrefs.DeleteKey(unlockKey);
            foreach(var old in oldSlots)
            {
                SaveSystem.SetSelectedAccessory(old.slot,old.value);
                if(!old.has) PlayerPrefs.DeleteKey("AccessorySlot_"+old.slot);
            }
            PlayerPrefs.Save();GameManager.Instance?.NotifyCoinsChanged();
        }
    }

    [MenuItem("ClimbUp/Skins/Render Wardrobe Shop")]
    public static void RenderShop()
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Open Menu or UIReview in Play Mode to capture the prefab UI.");
        var controller = UnityEngine.Object.FindFirstObjectByType<SkinShopController>();
        if (controller == null) throw new InvalidOperationException("No wardrobe in the active scene.");
        controller.Open();
        Directory.CreateDirectory("Temp/SkinWork/Unity");
        // ScreenCapture includes overlay canvases, unlike PreviewRenderUtility.
        EditorApplication.delayCall += () =>
        {
            if (!Application.isPlaying || controller == null) return;
            Canvas.ForceUpdateCanvases();
            ScreenCapture.CaptureScreenshot("Temp/SkinWork/Unity/shop-current.png");
            Debug.Log("[Wardrobe] Capturing the current slot to Temp/SkinWork/Unity/shop-current.png");
        };
    }
    private static void Require(bool condition,string message) { if(!condition) throw new Exception(message); }
}
