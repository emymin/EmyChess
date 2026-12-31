#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Emychess.EditorTools
{
    /// <summary>Binds the real built-in font atlas to the depth-tested notation material.</summary>
    [InitializeOnLoad]
    public static class RepairBoardNotationMaterial
    {
        private const string MaterialGuid = "a64dc242d9ec4d8eb38d659910c186ce";

        static RepairBoardNotationMaterial()
        {
            EditorApplication.delayCall += Repair;
        }

        private static void Repair()
        {
            string materialPath = AssetDatabase.GUIDToAssetPath(MaterialGuid);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (material == null || font == null || font.material == null) return;

            font.RequestCharactersInTexture("abcdefgh12345678", 64, FontStyle.Normal);
            Texture fontAtlas = font.material.mainTexture;
            if (fontAtlas == null || material.mainTexture == fontAtlas) return;

            material.mainTexture = fontAtlas;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("[EmyChess] Board notation font atlas repaired.");
        }
    }
}
#endif
