using UdonSharp;
using UnityEngine;

namespace Emychess.Interactions
{
    /// <summary>A square that a desktop player can click. It is only active while the selected piece can go there.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class LegalMoveTarget : UdonSharpBehaviour
    {
        [HideInInspector] public Board board;
        [HideInInspector] public int x;
        [HideInInspector] public int y;

        public override void Interact()
        {
            board._ClickSquare(x, y);
        }
    }
}
