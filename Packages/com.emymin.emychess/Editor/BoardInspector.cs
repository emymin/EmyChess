#if !COMPILER_UDONSHARP && UNITY_EDITOR
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

namespace Emychess
{
    /// <summary>
    /// Inspector for the <see cref="Board"/> behaviour. It can fill the piece sets with the chosen number of pieces.
    /// </summary>
    [CustomEditor(typeof(Board))]
    public class BoardInspector : Editor
    {
        /// <summary>The order of <see cref="Board.piecePrefabs"/> and <see cref="Board.pieceAmounts"/>.</summary>
        private static readonly string[] Types = { "pawn", "bishop", "king", "knight", "queen", "rook" };

        public override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Prefab and number of the pieces", EditorStyles.boldLabel);
            SerializedProperty prefabs = serializedObject.FindProperty(nameof(Board.piecePrefabs));
            SerializedProperty amounts = serializedObject.FindProperty(nameof(Board.pieceAmounts));
            prefabs.arraySize = Types.Length;
            amounts.arraySize = Types.Length;
            for (int i = 0; i < Types.Length; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(prefabs.GetArrayElementAtIndex(i), new GUIContent(Types[i]));
                EditorGUILayout.PropertyField(amounts.GetArrayElementAtIndex(i), GUIContent.none, GUILayout.Width(50f));
                EditorGUILayout.EndHorizontal();
            }
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.HelpBox("Pieces can only be generated inside the prefab, or after it was unpacked.", MessageType.Info);
            if (GUILayout.Button("Generate pieces")) GeneratePieces((Board)target);
        }

        private static void GeneratePieces(Board board)
        {
            if (PrefabUtility.GetPrefabInstanceStatus(board.pieceSets[0].gameObject) != PrefabInstanceStatus.NotAPrefab)
            {
                Debug.LogError("[EmyChess] The board is part of a prefab instance. Open the prefab or unpack it first.", board);
                return;
            }
            foreach (Transform set in board.pieceSets)
            {
                int type = System.Array.IndexOf(Types, set.name);
                while (set.childCount > 0) DestroyImmediate(set.GetChild(0).gameObject);
                for (int i = 0; i < board.pieceAmounts[type]; i++) GeneratePiece(board, set, board.piecePrefabs[type], i);
                EditorUtility.SetDirty(set);
            }
            Debug.Log("[EmyChess] Pieces generated.", board);
        }

        private static void GeneratePiece(Board board, Transform set, GameObject prefab, int number)
        {
            GameObject spawned = (GameObject)PrefabUtility.InstantiatePrefab(prefab, set);
            spawned.name = set.name + number;
            spawned.SetActive(false);
            Piece piece = spawned.GetComponent<Piece>();
            piece.board = board;
            piece.type = set.name;
            EditorUtility.SetDirty(piece);
        }
    }
}
#endif
