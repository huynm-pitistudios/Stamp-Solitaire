// Tự động đặt Import Settings cho toàn bộ sprite trong Assets/BuuCuc/Art
// (Sprite 2D, không mipmap, 9-slice cho nút/panel/biển). Đặt file này trong thư mục Editor.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class BuuCucImportSettings : AssetPostprocessor
{
    [InitializeOnLoadMethod]
    static void EnsureSpriteImport()
    {
        EditorApplication.delayCall += () =>
        {
            const string sample = "Assets/GameAssets/BuuCuc/Art/UI/btn_round_blue.png";
            var importer = AssetImporter.GetAtPath(sample) as TextureImporter;
            if (importer == null || importer.spriteBorder != Vector4.zero)
                return;
            AssetDatabase.ImportAsset("Assets/GameAssets/BuuCuc/Art", ImportAssetOptions.ImportRecursive);
        };
    }

    const string Root = "Assets/GameAssets/BuuCuc/";

    // Border 9-slice theo thứ tự Unity: (left, bottom, right, top) tính bằng pixel của ảnh.
    static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
    {
        { "Art/UI/badge_brown.png", new Vector4(53, 53, 53, 53) },
        { "Art/UI/badge_red.png", new Vector4(45, 45, 45, 45) },
        { "Art/UI/btn_round_blue.png", new Vector4(55, 67, 55, 55) },
        { "Art/UI/btn_round_blue_pressed.png", new Vector4(55, 67, 55, 55) },
        { "Art/UI/btn_round_orange.png", new Vector4(55, 67, 55, 55) },
        { "Art/UI/btn_round_orange_pressed.png", new Vector4(55, 67, 55, 55) },
        { "Art/UI/btn_round_yellow.png", new Vector4(55, 67, 55, 55) },
        { "Art/UI/btn_round_yellow_pressed.png", new Vector4(55, 67, 55, 55) },
        { "Art/UI/btn_wide_amber.png", new Vector4(37, 46, 37, 37) },
        { "Art/UI/btn_wide_green.png", new Vector4(37, 46, 37, 37) },
        { "Art/UI/move_box.png", new Vector4(31, 31, 31, 31) },
        { "Art/UI/panel_popup.png", new Vector4(49, 73, 49, 49) },
        { "Art/UI/progress_bg.png", new Vector4(28, 28, 28, 28) },
        { "Art/UI/progress_fill.png", new Vector4(22, 22, 22, 22) },
        { "Art/UI/sign_slot_books.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_done.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_empty.png", new Vector4(28, 28, 28, 28) },
        { "Art/UI/sign_slot_flowers.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_letters.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_parcels.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_postcards.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_stamps.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_sweets.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/sign_slot_toys.png", new Vector4(28, 40, 28, 28) },
        { "Art/UI/toast_bg.png", new Vector4(37, 37, 37, 37) }
    };

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root + "Art/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 2048;
        ti.spritePixelsPerUnit = 100;
        ti.wrapMode = assetPath.Contains("_tile") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

        string rel = assetPath.Substring((Root + "Art/").Length);
        if (Borders.TryGetValue("Art/" + rel, out var b)) ti.spriteBorder = b;
    }
}
