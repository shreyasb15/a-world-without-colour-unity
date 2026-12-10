using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>The Paints &amp; Co. truck: Interact opens the upgrade shop.</summary>
    public class ShopStation : Interactable
    {
        [Tooltip("The shop screen to open. If empty, the scene's ShopUI is used.")]
        public ShopUI shop;

        void Reset() => prompt = "Open Paints & Co.";

        public override void Interact(PainterController painter)
        {
            var ui = shop != null ? shop : ShopUI.Instance;
            if (ui != null) ui.Open();
        }
    }
}
