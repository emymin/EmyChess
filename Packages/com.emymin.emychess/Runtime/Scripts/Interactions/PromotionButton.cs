
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

namespace Emychess.Interactions
{
    public class PromotionButton : UdonSharpBehaviour
    {
        public PromotionPicker picker;
        public string promotionType;
        public Text availableCountLabel;

        /// <summary>
        /// Refresh the counter showing how many pieces of the <see cref="promotionType"/> are left to be spawned
        /// </summary>
        public void _RefreshCounter()
        {
            int available = picker.board.GetPiecesAvailableCount(promotionType);
            if (availableCountLabel != null) availableCountLabel.text = available.ToString();
            DisableInteractive = promotionType == "pawn" || available <= 0;
        }

        public override void Interact()
        {
            picker.PromoteTo(promotionType);
        }
    }

}
