using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuuCuc
{
    [Serializable] public class WordData
    {
        public string label;        // "PARIS"
        public string emojiSprite;  // đường dẫn tương đối trong BuuCuc/, vd Art/Emoji/letters_paris.png
        public string vi;           // nghĩa tiếng Việt
        public string pos;          // noun / adjective / phrase
        public string definitionEn; // định nghĩa tiếng Anh
    }

    [Serializable] public class TopicData
    {
        public int id;
        public string nameEn;       // "LETTERS"
        public string nameVi;       // "thư"
        public string iconSprite;
        public int hue;             // 0-360, dùng cho màu viền/nền
        public string cardShape;    // l=thư, p=bưu kiện, s=tem, c=bưu thiếp, f=mặc định
        public string frontSprite;
        public string frontImageSprite;
        public string slotSprite;
        public List<WordData> words;
    }

    [Serializable] public class CharacterData
    {
        public int id;
        public string name;
        public string sprite;
        public string vector;
    }

    [Serializable] public class GameDataRoot
    {
        public List<TopicData> topics;
        public List<CharacterData> characters;
    }

    public static class GameDataLoader
    {
        // Kéo topics_and_characters.json vào ô TextAsset rồi gọi Load.
        public static GameDataRoot Load(TextAsset json) => JsonUtility.FromJson<GameDataRoot>(json.text);

        public const string AssetRoot = "Assets/GameAssets/BuuCuc/";

        // relPath dạng "Art/Emoji/letters_paris.png".
        // Chỉ dùng trong Editor; khi build hãy dùng Addressables/Resources hoặc gán sẵn bằng tay.
#if UNITY_EDITOR
        public static Sprite LoadSprite(string relPath) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(AssetRoot + relPath);
#endif
    }
}
