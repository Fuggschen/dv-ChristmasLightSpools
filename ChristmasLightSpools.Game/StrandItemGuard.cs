using DV.Customization.Gadgets;
using DV.InventorySystem;
using DV.Utils;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // A strand item exists only while its strand is mounted. Vanilla hands the item back when the strand
    // is hammered off or its car is deleted, and moves it to Lost & Found when the car is gone on load.
    // Placed again the vanilla way, it would be a clip without an end point, so it is destroyed instead.
    public class StrandItemGuard : MonoBehaviour
    {
        private GadgetItem? gadgetItem;

        private void Start()
        {
            gadgetItem = GetComponent<GadgetItem>();
        }

        private void Update()
        {
            if (gadgetItem == null || gadgetItem.Gadget == null || gadgetItem.Gadget.IsLinked) return;

            // While a save loads, items exist for a frame before their gadget is placed again.
            var loader = SingletonBehaviour<StartingItemsController>.Instance;
            if (loader == null || !loader.itemsLoaded) return;

            var item = gadgetItem.Item;
            SingletonBehaviour<Inventory>.Instance.DropItemFromHandsOrInventory(gameObject);
            SingletonBehaviour<Inventory>.Instance.PurgeFromInventory(gameObject);
            SingletonBehaviour<StorageController>.Instance.RemoveItemFromStorageItemList(item);
            Destroy(gadgetItem.Gadget.gameObject);
            Destroy(gameObject);
        }
    }
}
