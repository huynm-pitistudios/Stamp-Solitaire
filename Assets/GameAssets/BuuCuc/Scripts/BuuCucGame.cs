using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;

namespace BuuCuc
{
    /// <summary>
    /// Scene prototype của Bưu Cục Xếp Bài. Dựng toàn bộ bàn chơi 390×780 từ asset đã import
    /// và chơi đúng luật của bản HTML: kéo chuỗi cùng chủ đề, giao quầy, rút bài, hoàn tác, gợi ý, từ điển.
    /// </summary>
    public class BuuCucGame : MonoBehaviour
    {
        const string c_LevelKey = "BuuCucLevel";
        const float c_CardW = 66f;
        const float c_CardH = 88f;
        const float c_TableauTop = 372f;
        const float c_StockX = 312f;
        const float c_StockY = 262f;
        const float c_WasteX = 226f;
        const float c_WasteY = 262f;
        const float c_SlotY = 170f;
        const float c_SlotW = 112f;
        const float c_SlotH = 78f;

        static readonly Color c_Ink = new Color(0.290196f, 0.2f, 0.12549f, 1f);
        static readonly Color c_Brown = new Color(0.352941f, 0.227451f, 0.109804f, 1f);
        static readonly Color c_Accent = new Color(0.701961f, 0.329412f, 0.117647f, 1f);
        static readonly Color c_Label = new Color(0.227451f, 0.156863f, 0.078431f, 1f);
        static readonly Color c_Backdrop = new Color(0.168627f, 0.101961f, 0.054902f, 1f);
        static readonly Color c_Hint = new Color(1f, 0.831373f, 0f, 1f);

        readonly BuuCucSession m_Session = new BuuCucSession();
        readonly Dictionary<string, Sprite> m_Sprites = new Dictionary<string, Sprite>();

        RectTransform m_Board;
        RectTransform m_Catcher;
        RectTransform m_CardLayer;
        CardView[] m_Views = Array.Empty<CardView>();
        SlotView[] m_SlotViews;
        CharacterView[] m_CharacterViews;
        Sprite[] m_CharacterSprites = Array.Empty<Sprite>();
        UnityEngine.UI.Image[] m_ColumnSlots;
        UnityEngine.UI.Outline[] m_ColumnOutlines;
        UnityEngine.UI.Image m_Refresh;
        TextMeshProUGUI m_StockCount;
        GameObject m_StockBadge;
        TextMeshProUGUI m_MoveText;
        TextMeshProUGUI m_LevelText;
        TextMeshProUGUI m_ProgressText;
        TextMeshProUGUI m_LeftText;
        TextMeshProUGUI m_UndoText;
        TextMeshProUGUI m_HintText;
        RectTransform m_ProgressFill;
        CanvasGroup m_ToastGroup;
        TextMeshProUGUI m_ToastText;
        RectTransform m_Overlay;
        RectTransform m_Panel;
        TextMeshProUGUI m_PopupTitle;
        RectTransform m_PopupScroll;
        RectTransform m_PopupContent;
        RectTransform m_PopupButtons;
        UnityEngine.UI.ScrollRect m_Scroll;
        TMP_FontAsset m_UiFont;
        TMP_FontAsset m_CardFont;

        int m_Salt;
        int m_FlowToken;
        int m_FlashSlot = -1;
        int m_FlashTopic = -1;
        int m_FlashCount;
        float m_FlashUntil;
        float m_ToastUntil;
        float m_HintUntil;
        float m_LastDraw = -10f;
        bool m_PopupOpen;
        bool[] m_CharBusy = new bool[3];
        readonly List<UnityEngine.UI.Outline> m_HintMarks = new List<UnityEngine.UI.Outline>();

        bool m_Dragging;
        bool m_Resolved;
        bool m_FromWaste;
        int m_SourceColumn;
        float m_GrabX;
        float m_GrabY;
        float m_LastX;
        float m_LastY;
        List<int> m_DragRun;

        #region Unity lifecycle

        void Awake()
        {
            ConfigureCanvas();
            if (!LoadArt())
            {
                ShowLoadError();
                return;
            }

            BuildTable();
            int level = Mathf.Max(1, PlayerPrefs.GetInt(c_LevelKey, 1));
            Deal(level, true, false);
        }

        void OnDestroy()
        {
            if (m_UiFont != null)
                Destroy(m_UiFont);
            if (m_CardFont != null && m_CardFont != m_UiFont)
                Destroy(m_CardFont);
        }

        void LateUpdate()
        {
            float blend = 1f - Mathf.Exp(-Time.deltaTime / 0.07f);
            for (int i = 0; i < m_Views.Length; i++)
            {
                CardView view = m_Views[i];
                if (view == null || !view.Rect.gameObject.activeSelf)
                    continue;
                if (m_Dragging && m_DragRun != null && m_DragRun.Contains(i))
                    continue;

                view.Shown = Vector2.Lerp(view.Shown, view.Target, blend);
                if ((view.Shown - view.Target).sqrMagnitude < 0.2f)
                    view.Shown = view.Target;
                view.Rect.anchoredPosition = new Vector2(view.Shown.x, -view.Shown.y);
            }

            if (m_ToastGroup != null && Time.unscaledTime > m_ToastUntil)
                m_ToastGroup.alpha = Mathf.MoveTowards(m_ToastGroup.alpha, 0f, Time.deltaTime * 4f);

            if (m_FlashUntil > 0f && Time.unscaledTime >= m_FlashUntil)
            {
                m_FlashUntil = 0f;
                m_FlashSlot = -1;
                ApplySlots();
            }

            if (m_HintUntil > 0f && Time.unscaledTime >= m_HintUntil)
                ClearHint();
        }

        #endregion

        #region Input

        public void HandleDown(PointerEventData eventData)
        {
            m_Resolved = false;
            m_Dragging = false;
            m_DragRun = null;
            if (m_PopupOpen || m_Session.Over || m_Board == null)
                return;
            if (!ScreenToHtml(eventData.position, eventData.pressEventCamera, out float x, out float y))
                return;

            if (x >= c_StockX && x <= c_StockX + c_CardW && y >= c_StockY && y <= c_StockY + c_CardH)
            {
                if (Time.unscaledTime - m_LastDraw < 0.25f)
                {
                    m_Resolved = true;
                    return;
                }

                m_LastDraw = Time.unscaledTime;
                HandleResult(m_Session.Draw());
                m_Resolved = true;
                return;
            }

            int id = HitCard(x, y);
            if (id < 0)
                return;

            m_FromWaste = m_Session.IsWasteTop(id);
            m_SourceColumn = m_Session.ColumnOf(id);
            if (!m_FromWaste && m_SourceColumn < 0)
                return;

            List<int> run = m_FromWaste
                ? new List<int> { id }
                : m_Session.PickColumnRun(m_SourceColumn);
            if (run.Count == 0)
                return;

            m_DragRun = run;
            Vector2 origin = m_Views[run[0]].Shown;
            m_GrabX = x - origin.x;
            m_GrabY = y - origin.y;
            m_LastX = x;
            m_LastY = y;
        }

        public void HandleDrag(PointerEventData eventData)
        {
            if (m_Resolved || m_DragRun == null)
                return;
            if (!ScreenToHtml(eventData.position, eventData.pressEventCamera, out float x, out float y))
                return;

            m_Dragging = true;
            m_LastX = x;
            m_LastY = y;
            for (int i = 0; i < m_DragRun.Count; i++)
            {
                CardView view = m_Views[m_DragRun[i]];
                view.Shown = new Vector2(x - m_GrabX, y - m_GrabY + i * 24f);
                view.Rect.anchoredPosition = new Vector2(view.Shown.x, -view.Shown.y);
                view.Rect.SetAsLastSibling();
                view.Shadow.enabled = true;
            }
        }

        public void HandleUp(PointerEventData eventData)
        {
            if (ScreenToHtml(eventData.position, eventData.pressEventCamera, out float x, out float y))
            {
                m_LastX = x;
                m_LastY = y;
            }

            FinishDrag();
        }

        #endregion

        #region Deal and rules glue

        void Deal(int level, bool resetSalt, bool incrementSalt)
        {
            StopAllCoroutines();
            m_FlowToken++;
            m_Dragging = false;
            m_DragRun = null;
            m_Resolved = true;
            ClosePopup();
            if (resetSalt)
                m_Salt = 0;
            if (incrementSalt)
                m_Salt++;
            for (int i = 0; i < m_CharBusy.Length; i++)
                m_CharBusy[i] = false;
            m_FlashSlot = -1;
            m_FlashUntil = 0f;
            ClearHint();

            m_Session.NewGame(level, m_Salt);
            RebuildCards();
            LayoutCards(true);
            ApplySlots();
            ApplyHud();
            ApplyStockChrome();
        }

        void HandleResult(MoveResult result)
        {
            if (!string.IsNullOrEmpty(result.Toast))
                Toast(result.Toast);

            if (result.ClearedSlot)
            {
                TopicData topic = m_Session.Topics[result.FinishedTopic];
                Toast(topic.nameEn + " xong!");
                m_FlashSlot = result.SlotIndex;
                m_FlashTopic = result.FinishedTopic;
                m_FlashCount = result.FinishedCount;
                m_FlashUntil = Time.unscaledTime + 1f;
                m_CharBusy[result.SlotIndex] = true;
                StartCoroutine(LeaveCustomer(result.SlotIndex, m_Session.GetSlot(result.SlotIndex).Character));
            }

            if (result.Won)
            {
                PlayerPrefs.SetInt(c_LevelKey, m_Session.Level + 1);
                PlayerPrefs.Save();
                int stars = m_Session.Moves >= m_Session.TotalCards * 1.1f ? 3
                    : m_Session.Moves >= m_Session.TotalCards * 0.5f ? 2 : 1;
                int token = ++m_FlowToken;
                StartCoroutine(ShowEnd(token, true, stars));
            }
            else if (result.Lost)
            {
                int token = ++m_FlowToken;
                StartCoroutine(ShowEnd(token, false, 0));
            }

            LayoutCards(false);
            ApplySlots();
            ApplyHud();
            ApplyStockChrome();
        }

        IEnumerator ShowEnd(int token, bool won, int stars)
        {
            yield return new WaitForSecondsRealtime(won ? 0.9f : 0.6f);
            if (token != m_FlowToken || !m_Session.Over)
                yield break;
            if (won)
                OpenWin(stars);
            else
                OpenLose();
        }

        void OnUndo()
        {
            if (m_PopupOpen || m_Dragging || !m_Session.Undo())
                return;

            StopAllCoroutines();
            m_FlowToken++;
            for (int i = 0; i < m_CharBusy.Length; i++)
                m_CharBusy[i] = false;
            m_FlashSlot = -1;
            m_FlashUntil = 0f;
            ClearHint();
            LayoutCards(false);
            ApplySlots();
            ApplyHud();
            ApplyStockChrome();
        }

        void OnHint()
        {
            if (m_PopupOpen || m_Session.Over || m_Session.HintCharges < 1)
                return;
            if (!m_Session.TryFindHint(out List<int> run, out _, out _, out bool toSlot, out int target))
            {
                Toast("Hết nước đi: hãy rút bài ở chồng bên phải");
                return;
            }

            m_Session.SpendHint();
            ApplyHud();
            ClearHint();
            m_HintUntil = Time.unscaledTime + 1.8f;
            Mark(m_Views[run[0]].Outline);
            if (toSlot)
                Mark(m_SlotViews[target].Outline);
            else if (m_Session.GetColumn(target).Count > 0)
                Mark(m_Views[m_Session.GetColumn(target)[m_Session.GetColumn(target).Count - 1]].Outline);
            else
                Mark(m_ColumnOutlines[target]);
        }

        void FinishDrag()
        {
            if (m_Resolved)
                return;
            m_Resolved = true;
            if (m_DragRun == null)
                return;

            List<int> run = m_DragRun;
            bool fromWaste = m_FromWaste;
            int source = m_SourceColumn;
            bool dragged = m_Dragging;
            m_DragRun = null;
            m_Dragging = false;
            for (int i = 0; i < run.Count; i++)
                m_Views[run[i]].Shadow.enabled = false;

            if (!dragged)
            {
                LayoutCards(false);
                return;
            }

            float lx = m_LastX - m_GrabX + c_CardW * 0.5f;
            float ly = m_LastY - m_GrabY + c_CardH * 0.5f;
            bool found = false;
            bool toSlot = false;
            int target = -1;
            for (int i = 0; i < 5; i++)
            {
                float columnX = ColumnX(i);
                if (lx > columnX - 6f && lx < columnX + c_CardW + 6f && ly > c_TableauTop - 25f && ly < 700f)
                {
                    found = true;
                    target = i;
                    break;
                }
            }

            if (!found)
            {
                for (int i = 0; i < 3; i++)
                {
                    float slotX = SlotX(i);
                    if (lx > slotX - 8f && lx < slotX + c_SlotW + 8f && ly > c_SlotY - 15f && ly < c_SlotY + c_SlotH + 25f)
                    {
                        found = true;
                        toSlot = true;
                        target = i;
                        break;
                    }
                }
            }

            if (!found)
            {
                LayoutCards(false);
                return;
            }

            HandleResult(m_Session.TryMove(fromWaste, source, run, toSlot, target));
        }

        #endregion

        #region Layout

        void LayoutCards(bool snap)
        {
            var pose = new Dictionary<int, Vector3>();
            for (int column = 0; column < 5; column++)
            {
                IReadOnlyList<int> pile = m_Session.GetColumn(column);
                float gapSum = 0f;
                for (int row = 0; row < pile.Count - 1; row++)
                    gapSum += m_Session.Cards[pile[row]].FaceUp ? 26f : 14f;
                float scale = Mathf.Min(1f, (690f - c_TableauTop - c_CardH) / Mathf.Max(1f, gapSum));
                float y = c_TableauTop;
                for (int row = 0; row < pile.Count; row++)
                {
                    pose[pile[row]] = new Vector3(ColumnX(column), y, row + 1);
                    if (row < pile.Count - 1)
                        y += (m_Session.Cards[pile[row]].FaceUp ? 26f : 14f) * scale;
                }
            }

            IReadOnlyList<int> stock = m_Session.Stock;
            for (int i = 0; i < stock.Count; i++)
                pose[stock[i]] = new Vector3(c_StockX, c_StockY, 100 - Mathf.Min(i, 90));

            IReadOnlyList<int> waste = m_Session.Waste;
            for (int i = 0; i < waste.Count; i++)
            {
                int fan = Mathf.Min(waste.Count - 1 - i, 2);
                pose[waste[i]] = new Vector3(c_WasteX - fan * 24f, c_WasteY, 110 + i);
            }

            var order = new List<int>();
            for (int i = 0; i < m_Views.Length; i++)
            {
                CardView view = m_Views[i];
                if (!pose.TryGetValue(i, out Vector3 at))
                {
                    view.Rect.gameObject.SetActive(false);
                    continue;
                }

                view.Rect.gameObject.SetActive(true);
                view.Target = new Vector2(at.x, at.y);
                view.Z = Mathf.RoundToInt(at.z);
                if (snap)
                    view.Shown = view.Target;
                view.Rect.anchoredPosition = new Vector2(view.Shown.x, -view.Shown.y);
                ApplyFace(m_Session.Cards[i], view);
                order.Add(i);
            }

            order.Sort((a, b) => m_Views[a].Z.CompareTo(m_Views[b].Z));
            for (int i = 0; i < order.Count; i++)
                m_Views[order[i]].Rect.SetSiblingIndex(i);
        }

        void ApplyFace(PlayingCard card, CardView view)
        {
            TopicData topic = m_Session.Topics[card.Topic];
            WordData word = m_Session.WordOf(card);
            if (!card.FaceUp)
            {
                view.Face.sprite = Sprite("Art/Cards/card_back.png");
                view.Emoji.enabled = false;
                view.Label.enabled = false;
                return;
            }

            view.Face.sprite = Sprite(card.ImageMode ? topic.frontImageSprite : topic.frontSprite);
            view.Emoji.enabled = card.ImageMode;
            view.Label.enabled = !card.ImageMode;
            if (card.ImageMode)
            {
                view.Emoji.sprite = Sprite(word.emojiSprite);
                return;
            }

            int length = word.label.Length;
            view.Label.fontSize = length > 7 ? 12f : length > 5 ? 15f : 19f;
            view.Label.text = word.label;
        }

        void ApplySlots()
        {
            if (m_SlotViews == null)
                return;

            for (int i = 0; i < 3; i++)
            {
                bool flash = m_FlashSlot == i && Time.unscaledTime < m_FlashUntil;
                if (flash)
                    ShowTopic(i, m_FlashTopic, m_FlashCount, m_FlashCount, true);
                else
                {
                    SlotState slot = m_Session.GetSlot(i);
                    if (slot.Topic < 0)
                        ShowFinished(i);
                    else
                        ShowTopic(i, slot.Topic, slot.Have, slot.Need, false);
                }

                ApplyCharacter(i);
            }
        }

        void ShowTopic(int index, int topicId, int have, int need, bool flash)
        {
            SlotView view = m_SlotViews[index];
            TopicData topic = m_Session.Topics[topicId];
            view.Plate.sprite = Sprite(flash ? "Art/UI/sign_slot_done.png" : topic.slotSprite);
            view.Plate.color = Color.white;
            view.Icon.enabled = true;
            view.Icon.sprite = Sprite(topic.iconSprite);
            view.Title.enabled = true;
            view.Title.text = topic.nameEn;
            view.Title.fontSize = topic.nameEn.Length > 8 ? 12f : 15f;
            view.Count.enabled = true;
            view.Count.text = have + "/" + need;
            view.Done.enabled = false;
            view.Picture.enabled = topicId == m_Session.ImageTopic;
            view.Rect.localScale = Vector3.one * (flash ? 1.12f : 1f);
        }

        void ShowFinished(int index)
        {
            SlotView view = m_SlotViews[index];
            view.Plate.sprite = Sprite("Art/UI/sign_slot_empty.png");
            view.Icon.enabled = false;
            view.Title.enabled = false;
            view.Count.enabled = false;
            view.Picture.enabled = false;
            view.Done.enabled = true;
            view.Done.text = "XONG";
            view.Rect.localScale = Vector3.one;
        }

        void ApplyCharacter(int index)
        {
            if (m_CharBusy[index])
                return;

            CharacterView view = m_CharacterViews[index];
            view.Rect.anchoredPosition = view.Home;
            int id = m_Session.GetSlot(index).Character;
            if (id < 0 || id >= m_CharacterSprites.Length || m_CharacterSprites[id] == null)
            {
                view.Group.alpha = 0f;
                return;
            }

            view.Image.sprite = m_CharacterSprites[id];
            view.Group.alpha = 1f;
        }

        IEnumerator LeaveCustomer(int slot, int nextCharacter)
        {
            m_CharBusy[slot] = true;
            CharacterView view = m_CharacterViews[slot];
            float elapsed = 0f;
            while (elapsed < 0.55f)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / 0.55f);
                view.Rect.anchoredPosition = view.Home + new Vector2(170f * u, 0f);
                view.Group.alpha = 1f - u;
                yield return null;
            }

            if (nextCharacter < 0 || nextCharacter >= m_CharacterSprites.Length)
            {
                view.Group.alpha = 0f;
                view.Rect.anchoredPosition = view.Home;
                m_CharBusy[slot] = false;
                yield break;
            }

            view.Image.sprite = m_CharacterSprites[nextCharacter];
            elapsed = 0f;
            while (elapsed < 0.55f)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / 0.55f);
                view.Rect.anchoredPosition = view.Home + new Vector2(-170f * (1f - u), 0f);
                view.Group.alpha = u;
                yield return null;
            }

            view.Rect.anchoredPosition = view.Home;
            view.Group.alpha = 1f;
            m_CharBusy[slot] = false;
        }

        void ApplyHud()
        {
            m_MoveText.text = "LƯỢT\n<size=22>" + m_Session.Moves + "</size>";
            m_LevelText.text = "MÀN " + m_Session.Level;
            int doneTopics = m_Session.TopicCount - m_Session.TopicsLeft;
            m_ProgressText.text = doneTopics + "/" + m_Session.TopicCount;
            float amount = m_Session.TopicCount == 0 ? 0f : (float)doneTopics / m_Session.TopicCount;
            m_ProgressFill.gameObject.SetActive(amount > 0.001f);
            m_ProgressFill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
            m_UndoText.text = m_Session.UndoCharges.ToString();
            m_HintText.text = m_Session.HintCharges.ToString();
            m_LeftText.text = "Còn " + m_Session.TopicsLeft + " chủ đề";
        }

        void ApplyStockChrome()
        {
            int stock = m_Session.Stock.Count;
            m_StockBadge.SetActive(stock > 0);
            m_StockCount.text = stock.ToString();
            m_Refresh.gameObject.SetActive(stock == 0 && m_Session.Waste.Count > 0);
        }

        int HitCard(float x, float y)
        {
            int best = -1;
            int bestZ = int.MinValue;
            for (int i = 0; i < m_Views.Length; i++)
            {
                CardView view = m_Views[i];
                if (!view.Rect.gameObject.activeSelf || !m_Session.Cards[i].FaceUp || m_Session.IsInStock(i))
                    continue;
                if (x < view.Shown.x || x > view.Shown.x + c_CardW || y < view.Shown.y || y > view.Shown.y + c_CardH)
                    continue;
                if (view.Z < bestZ)
                    continue;
                best = i;
                bestZ = view.Z;
            }

            return best;
        }

        #endregion

        #region Build

        void ConfigureCanvas()
        {
            var canvas = GetComponent<UnityEngine.Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390f, 780f);
            scaler.matchWidthOrHeight = 1f;
            if (GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
                gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        }

        bool LoadArt()
        {
#if UNITY_EDITOR
            string root = GameDataLoader.AssetRoot;
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Sprite", new[] { root + "Art" });
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith(root))
                    continue;
                UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path);
                string key = path.Substring(root.Length).Replace('\\', '/');
                for (int i = 0; i < assets.Length; i++)
                {
                    if (assets[i] is Sprite sprite)
                        m_Sprites[key] = sprite;
                }
            }

            TextAsset json = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(root + "Data/topics_and_characters.json");
            Font fredoka = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(root + "Fonts/Fredoka-Bold.ttf");
            Font nunito = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(root + "Fonts/Nunito-Bold-VietnameseFallback.ttf");
            if (json == null)
            {
                Debug.LogError("BuuCuc: thiếu topics_and_characters.json");
                return false;
            }

            GameDataRoot data = GameDataLoader.Load(json);
            int maxId = 0;
            foreach (TopicData topic in data.topics)
                maxId = Mathf.Max(maxId, topic.id);
            var topics = new TopicData[maxId + 1];
            foreach (TopicData topic in data.topics)
                topics[topic.id] = topic;
            m_Session.SetTopics(topics);

            m_CharacterSprites = new Sprite[data.characters.Count];
            foreach (CharacterData character in data.characters)
            {
                if (character.id >= 0 && character.id < m_CharacterSprites.Length)
                    m_CharacterSprites[character.id] = Sprite(character.sprite);
            }

            Font uiSource = nunito != null ? nunito : fredoka;
            if (uiSource == null)
            {
                Debug.LogError("BuuCuc: thiếu font Nunito/Fredoka");
                return false;
            }

            try
            {
                m_UiFont = CreateFont(uiSource);
m_CardFont = fredoka != null && fredoka != uiSource ? CreateFont(fredoka) : m_UiFont;
if (m_CardFont != m_UiFont)
{
    if (m_CardFont.fallbackFontAssetTable == null)
        m_CardFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
    m_CardFont.fallbackFontAssetTable.Add(m_UiFont);
}
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }

            return m_UiFont != null;
#else
            Debug.LogError("Prototype Bưu Cục nạp sprite trong Unity Editor.");
            return false;
#endif
        }

        void ShowLoadError()
        {
            var rect = CreateRect("LoadError", transform);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(320f, 80f);
            var text = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = 18;
            text.color = Color.white;
            text.text = "Không nạp được asset Bưu Cục.";
        }

        static TMP_FontAsset CreateFont(Font source)
        {
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
                source, 90, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.hideFlags = HideFlags.HideAndDontSave;
            return asset;
        }

        void BuildTable()
        {
            var backdrop = CreateRect("Backdrop", transform);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            var backdropImage = backdrop.gameObject.AddComponent<UnityEngine.UI.Image>();
            backdropImage.color = c_Backdrop;
            backdropImage.raycastTarget = false;

            m_Board = CreateRect("Board", transform);
            m_Board.anchorMin = new Vector2(0.5f, 0.5f);
            m_Board.anchorMax = new Vector2(0.5f, 0.5f);
            m_Board.pivot = new Vector2(0f, 1f);
            m_Board.sizeDelta = new Vector2(390f, 780f);
            m_Board.anchoredPosition = new Vector2(-195f, 390f);

            var floor = CreateRect("Floor", m_Board);
            Place(floor, 0f, 0f, 390f, 780f);
            AddImage(floor, Sprite("Art/Background/wood_floor_full.png"), SpriteFit.Stretch);

            var wall = CreateRect("Wall", m_Board);
            Place(wall, 0f, 0f, 390f, 150f);
            AddImage(wall, Sprite("Art/Background/wall.png"), SpriteFit.Stretch);

            var counter = CreateRect("Counter", m_Board);
            Place(counter, 0f, 128f, 390f, 34f);
            AddImage(counter, Sprite("Art/Background/counter.png"), SpriteFit.Stretch);

            var mailbox = CreateRect("Mailbox", m_Board);
            Place(mailbox, 14f, 258f, 46f, 46f);
            AddImage(mailbox, Sprite("Art/Icons/icon_mailbox.png"), SpriteFit.Aspect);
            m_LeftText = AddLabel(m_Board, "Còn 0 chủ đề", 14f, 308f, 150f, 36f, 14f, Color.white, m_UiFont, TextAlignmentOptions.Left);
            AddShadow(m_LeftText.gameObject, new Color(0f, 0f, 0f, 0.7f), new Vector2(0f, -1f));

            m_ColumnSlots = new UnityEngine.UI.Image[5];
            m_ColumnOutlines = new UnityEngine.UI.Outline[5];
            for (int i = 0; i < 5; i++)
            {
                var slot = CreateRect("ColumnSlot" + i, m_Board);
                Place(slot, ColumnX(i), c_TableauTop, c_CardW, c_CardH);
                m_ColumnSlots[i] = AddImage(slot, Sprite("Art/Cards/card_placeholder.png"), SpriteFit.Stretch);
                m_ColumnOutlines[i] = AddOutline(slot.gameObject);
            }

            var waste = CreateRect("WasteSlot", m_Board);
            Place(waste, c_WasteX, c_WasteY, c_CardW, c_CardH);
            AddImage(waste, Sprite("Art/Cards/card_placeholder.png"), SpriteFit.Stretch);

            var stock = CreateRect("StockSlot", m_Board);
            Place(stock, c_StockX, c_StockY, c_CardW, c_CardH);
            AddImage(stock, Sprite("Art/Cards/card_placeholder.png"), SpriteFit.Stretch);
            var refresh = CreateRect("Refresh", stock);
            Place(refresh, 15f, 26f, 36f, 36f);
            m_Refresh = AddImage(refresh, Sprite("Art/Icons/icon_refresh.png"), SpriteFit.Aspect);
            m_Refresh.gameObject.SetActive(false);

            m_CharacterViews = new CharacterView[3];
            m_SlotViews = new SlotView[3];
            for (int i = 0; i < 3; i++)
            {
                var character = CreateRect("Character" + i, m_Board);
                PlaceCenter(character, SlotX(i) + 16f, 62f, 80f, 80f);
                var group = character.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                var image = AddImage(character, null, SpriteFit.Aspect);
                m_CharacterViews[i] = new CharacterView
                {
                    Rect = character,
                    Image = image,
                    Group = group,
                    Home = character.anchoredPosition
                };

                var sign = CreateRect("Sign" + i, m_Board);
                PlaceCenter(sign, SlotX(i), c_SlotY, c_SlotW, c_SlotH);
                var plate = AddImage(sign, Sprite("Art/UI/sign_slot_empty.png"), SpriteFit.Sliced);
                var icon = CreateRect("Icon", sign);
                Place(icon, 43f, 4f, 26f, 26f);
                var title = CreateRect("Title", sign);
                Place(title, 4f, 30f, 104f, 20f);
                var count = CreateRect("Count", sign);
                Place(count, 4f, 50f, 104f, 20f);
                var picture = CreateRect("Picture", sign);
                Place(picture, 90f, 50f, 16f, 16f);
                var done = CreateRect("Done", sign);
                Place(done, 8f, 24f, 96f, 30f);
                m_SlotViews[i] = new SlotView
                {
                    Rect = sign,
                    Plate = plate,
                    Icon = AddImage(icon, null, SpriteFit.Aspect),
                    Title = AddText(title, "", 15f, c_Brown, m_CardFont, TextAlignmentOptions.Center),
                    Count = AddText(count, "", 14f, c_Accent, m_UiFont, TextAlignmentOptions.Center),
                    Picture = AddImage(picture, Sprite("Art/Icons/icon_picture.png"), SpriteFit.Aspect),
                    Done = AddText(done, "XONG", 16f, Color.white, m_UiFont, TextAlignmentOptions.Center),
                    Outline = AddOutline(sign.gameObject)
                };
            }

            m_CardLayer = CreateRect("Cards", m_Board);
            m_CardLayer.anchorMin = Vector2.zero;
            m_CardLayer.anchorMax = Vector2.one;
            m_CardLayer.offsetMin = Vector2.zero;
            m_CardLayer.offsetMax = Vector2.zero;

            m_StockBadge = CreateRect("StockCount", m_Board).gameObject;
            Place(m_StockBadge.GetComponent<RectTransform>(), 348f, 254f, 28f, 26f);
            AddImage(m_StockBadge.GetComponent<RectTransform>(), Sprite("Art/UI/badge_brown.png"), SpriteFit.Sliced);
            var countLabel = CreateRect("Label", m_StockBadge.transform);
            Place(countLabel, 0f, 0f, 28f, 26f);
            m_StockCount = AddText(countLabel, "0", 13f, Color.white, m_UiFont, TextAlignmentOptions.Center);

            var moveBox = CreateRect("Moves", m_Board);
            Place(moveBox, 8f, 8f, 56f, 52f);
            AddImage(moveBox, Sprite("Art/UI/move_box.png"), SpriteFit.Sliced);
            var moveLabel = CreateRect("Label", moveBox);
            Place(moveLabel, 2f, 2f, 52f, 48f);
            m_MoveText = AddText(moveLabel, "LƯỢT", 11f, Color.white, m_UiFont, TextAlignmentOptions.Center);

            m_LevelText = AddLabel(m_Board, "MÀN 1", 0f, 6f, 390f, 32f, 25f, Color.white, m_UiFont, TextAlignmentOptions.Center);
            AddShadow(m_LevelText.gameObject, new Color(0.353f, 0.208f, 0.071f, 1f), new Vector2(0f, -2f));

            var progress = CreateRect("Progress", m_Board);
            Place(progress, 72f, 44f, 248f, 18f);
            AddImage(progress, Sprite("Art/UI/progress_bg.png"), SpriteFit.Sliced);
            m_ProgressFill = CreateRect("Fill", progress);
            m_ProgressFill.anchorMin = Vector2.zero;
            m_ProgressFill.anchorMax = new Vector2(0f, 1f);
            m_ProgressFill.offsetMin = new Vector2(2f, 2f);
            m_ProgressFill.offsetMax = new Vector2(-2f, -2f);
            AddImage(m_ProgressFill, Sprite("Art/UI/progress_fill.png"), SpriteFit.Sliced);
            var progressLabel = CreateRect("Label", progress);
            progressLabel.anchorMin = Vector2.zero;
            progressLabel.anchorMax = Vector2.one;
            progressLabel.offsetMin = Vector2.zero;
            progressLabel.offsetMax = Vector2.zero;
            m_ProgressText = AddText(progressLabel, "0/0", 12f, Color.white, m_UiFont, TextAlignmentOptions.Center);
            AddShadow(m_ProgressText.gameObject, new Color(0f, 0f, 0f, 0.45f), new Vector2(0f, -1f));

            var toast = CreateRect("Toast", m_Board);
            Place(toast, 35f, 340f, 320f, 44f);
            AddImage(toast, Sprite("Art/UI/toast_bg.png"), SpriteFit.Sliced);
            m_ToastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            m_ToastGroup.alpha = 0f;
            m_ToastGroup.blocksRaycasts = false;
            var toastLabel = CreateRect("Label", toast);
            Place(toastLabel, 8f, 6f, 304f, 32f);
            m_ToastText = AddText(toastLabel, "", 14f, Color.white, m_UiFont, TextAlignmentOptions.Center);

            m_Catcher = CreateRect("InputCatcher", m_Board);
            m_Catcher.anchorMin = Vector2.zero;
            m_Catcher.anchorMax = Vector2.one;
            m_Catcher.offsetMin = Vector2.zero;
            m_Catcher.offsetMax = Vector2.zero;
            m_Catcher.pivot = new Vector2(0f, 1f);
            var catcherImage = m_Catcher.gameObject.AddComponent<UnityEngine.UI.Image>();
            catcherImage.color = new Color(0f, 0f, 0f, 0f);
            catcherImage.raycastTarget = true;
            m_Catcher.gameObject.AddComponent<BuuCucPointer>().Init(this);

            m_UndoText = MakeRoundButton("Undo", 16f, 706f, 62f, "Art/UI/btn_round_blue.png", "Art/UI/btn_round_blue_pressed.png", "Art/Icons/icon_undo.png", OnUndo);
            m_HintText = MakeRoundButton("Hint", 92f, 706f, 62f, "Art/UI/btn_round_yellow.png", "Art/UI/btn_round_yellow_pressed.png", "Art/Icons/icon_bulb.png", OnHint);
            MakeRoundButton("Dictionary", 312f, 706f, 62f, "Art/UI/btn_round_orange.png", "Art/UI/btn_round_orange_pressed.png", "Art/Icons/icon_book.png", ShowDictionary, false);
            MakeRoundButton("Settings", 338f, 8f, 44f, "Art/UI/btn_round_blue.png", "Art/UI/btn_round_blue_pressed.png", "Art/Icons/icon_gear.png", ShowPause, false);

            BuildPopup();
        }

        void RebuildCards()
        {
            for (int i = m_CardLayer.childCount - 1; i >= 0; i--)
            {
                Transform child = m_CardLayer.GetChild(i);
                child.SetParent(null);
                Destroy(child.gameObject);
            }

            m_Views = new CardView[m_Session.Cards.Count];
            for (int i = 0; i < m_Session.Cards.Count; i++)
                m_Views[i] = CreateCard(m_Session.Cards[i]);
        }

        CardView CreateCard(PlayingCard card)
        {
            var rect = CreateRect("Card" + card.Id, m_CardLayer);
            Place(rect, 0f, 0f, c_CardW, c_CardH);
            var face = AddImage(rect, Sprite("Art/Cards/card_back.png"), SpriteFit.Stretch);
            var emojiRect = CreateRect("Emoji", rect);
            Place(emojiRect, 5f, 16f, 56f, 56f);
            var label = CreateRect("Label", rect);
            Place(label, 3f, 8f, 60f, 72f);
            var shadow = rect.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -6f);
            shadow.enabled = false;
            return new CardView
            {
                Rect = rect,
                Face = face,
                Emoji = AddImage(emojiRect, null, SpriteFit.Aspect),
                Label = AddText(label, "", 19f, c_Label, m_CardFont, TextAlignmentOptions.Center),
                Shadow = shadow,
                Outline = AddOutline(rect.gameObject)
            };
        }

        TextMeshProUGUI MakeRoundButton(string name, float x, float y, float size, string facePath, string pressedPath, string iconPath, UnityEngine.Events.UnityAction action, bool badge = true)
        {
            var rect = CreateRect(name, m_Board);
            Place(rect, x, y, size, size);
            var image = AddImage(rect, Sprite(facePath), SpriteFit.Sliced);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            button.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
            UnityEngine.UI.SpriteState state = button.spriteState;
            state.pressedSprite = Sprite(pressedPath);
            button.spriteState = state;
            button.onClick.AddListener(action);

            float icon = Mathf.Min(32f, size - 12f);
            var iconRect = CreateRect("Icon", rect);
            Place(iconRect, (size - icon) * 0.5f, (size - icon) * 0.5f - 2f, icon, icon);
            AddImage(iconRect, Sprite(iconPath), SpriteFit.Aspect);
            if (!badge)
                return null;

            var badgeRect = CreateRect("Badge", rect);
            Place(badgeRect, size - 16f, size - 16f, 22f, 22f);
            AddImage(badgeRect, Sprite("Art/UI/badge_red.png"), SpriteFit.Sliced);
            var label = CreateRect("Label", badgeRect);
            Place(label, 0f, 0f, 22f, 22f);
            return AddText(label, "0", 13f, Color.white, m_UiFont, TextAlignmentOptions.Center);
        }

        void BuildPopup()
        {
            m_Overlay = CreateRect("Overlay", m_Board);
            m_Overlay.anchorMin = Vector2.zero;
            m_Overlay.anchorMax = Vector2.one;
            m_Overlay.offsetMin = Vector2.zero;
            m_Overlay.offsetMax = Vector2.zero;
            var dim = m_Overlay.gameObject.AddComponent<UnityEngine.UI.Image>();
            dim.color = new Color(0f, 0f, 0f, 0.67f);
            dim.raycastTarget = true;

            m_Panel = CreateRect("Panel", m_Overlay);
            AddImage(m_Panel, Sprite("Art/UI/panel_popup.png"), SpriteFit.Sliced).raycastTarget = true;
            var title = CreateRect("Title", m_Panel);
            m_PopupTitle = AddText(title, "", 26f, c_Ink, m_UiFont, TextAlignmentOptions.Center);

            m_PopupScroll = CreateRect("Scroll", m_Panel);
            m_Scroll = m_PopupScroll.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            m_Scroll.horizontal = false;
            m_Scroll.vertical = true;
            m_Scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            m_Scroll.scrollSensitivity = 24f;

            var viewport = CreateRect("Viewport", m_PopupScroll);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            var viewportImage = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            m_PopupContent = CreateRect("Content", viewport);
            m_PopupContent.anchorMin = new Vector2(0f, 1f);
            m_PopupContent.anchorMax = new Vector2(1f, 1f);
            m_PopupContent.pivot = new Vector2(0.5f, 1f);
            m_PopupContent.anchoredPosition = Vector2.zero;
            m_PopupContent.sizeDelta = new Vector2(0f, 0f);
            var layout = m_PopupContent.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(0, 0, 0, 8);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = m_PopupContent.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            m_Scroll.viewport = viewport;
            m_Scroll.content = m_PopupContent;

            m_PopupButtons = CreateRect("Buttons", m_Panel);
            m_Overlay.gameObject.SetActive(false);
        }

        #endregion

        #region Popups

        void ShowPause()
        {
            int level = m_Session.Level;
            OpenPopup("Tạm dừng", 400f, content => AddBody(content, "Xếp nốt chủ đề cho khách ở quầy, hoặc xáo lại ván này."),
                ("Tiếp tục", null),
                ("Cách chơi", ShowRules),
                ("Chơi lại ván này", () => Deal(level, false, false)),
                ("Xáo ván mới", () => Deal(level, false, true)));
        }

        void ShowRules()
        {
            OpenPopup("Cách chơi", 520f, content => AddBody(content,
                "• Mỗi nhân vật ở quầy đang cần một chủ đề. Màu biển khớp màu lá bài.\n" +
                "• Chạm một lá để nhấc cả chuỗi cùng chủ đề trên cùng cột, rồi kéo vào nhân vật cần chủ đề đó.\n" +
                "• Đủ số lá thì nhân vật rời đi, nhân vật mới bước vào với chủ đề tiếp theo.\n" +
                "• Chỉ xếp chồng lá cùng chủ đề. Cột trống nhận mọi lá.\n" +
                "• Chạm chồng bài bên phải để rút lá. Hết bài, chạm lại để gom (không tốn lượt).\n" +
                "• Mỗi nước đi và mỗi lần rút tốn 1 lượt. Phục vụ hết chủ đề để thắng."),
                ("Đóng", null));
        }

        void ShowDictionary()
        {
            OpenPopup("Từ điển", 560f, content =>
            {
                AddBody(content, "Chạm một từ để xem loại từ, định nghĩa tiếng Anh và nghĩa tiếng Việt.");
                foreach (int topicId in m_Session.LevelTopicOrder)
                {
                    TopicData topic = m_Session.Topics[topicId];
                    AddBody(content, topic.nameEn + " · " + topic.nameVi + (topicId == m_Session.ImageTopic ? " (chủ đề hình)" : ""));
                    for (int i = 0; i < m_Session.Cards.Count; i++)
                    {
                        PlayingCard card = m_Session.Cards[i];
                        if (card.Topic == topicId)
                            AddWordButton(content, card);
                    }
                }
            }, ("Đóng", null));
        }

        void ShowDetail(int topicId, string label)
        {
            WordData word = null;
            foreach (WordData candidate in m_Session.Topics[topicId].words)
            {
                if (candidate.label == label)
                {
                    word = candidate;
                    break;
                }
            }

            if (word == null)
                return;

            string lookup = word.label.ToLowerInvariant().Replace(" ", "-");
            OpenPopup(word.label, 480f, content =>
            {
                var row = CreateRect("EmojiRow", content);
                var element = row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                element.preferredHeight = 72f;
                element.minHeight = 72f;
                var picture = CreateRect("Picture", row);
                Place(picture, 112f, 4f, 64f, 64f);
                AddImage(picture, Sprite(word.emojiSprite), SpriteFit.Aspect);
                AddBody(content, word.pos + "\n\n" + word.definitionEn + "\n\n" + word.vi);
            },
                ("Về từ điển", ShowDictionary),
                ("Cambridge", () => Application.OpenURL("https://dictionary.cambridge.org/dictionary/english/" + lookup)),
                ("Đóng", null));
        }

        void OpenWin(int stars)
        {
            int level = m_Session.Level;
            int moves = m_Session.Moves;
            OpenPopup("Xong màn " + level, 420f, content =>
            {
                var row = CreateRect("Stars", content);
                var element = row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                element.preferredHeight = 48f;
                element.minHeight = 48f;
                float start = (288f - stars * 40f) * 0.5f;
                for (int i = 0; i < stars; i++)
                {
                    var star = CreateRect("Star" + i, row);
                    Place(star, start + i * 40f, 6f, 36f, 36f);
                    AddImage(star, Sprite("Art/Icons/icon_star.png"), SpriteFit.Aspect);
                }

                AddBody(content, "Còn dư " + moves + " lượt.");
            },
                ("Màn tiếp theo", () => Deal(level + 1, true, false)),
                ("Chơi lại màn này", () => Deal(level, true, false)));
        }

        void OpenLose()
        {
            int level = m_Session.Level;
            int left = m_Session.TopicsLeft;
            OpenPopup("Hết lượt!", 360f, content => AddBody(content, "Còn " + left + " chủ đề chưa gom xong."),
                ("Thêm 15 lượt", () =>
                {
                    m_Session.GrantMoves(15);
                    ApplyHud();
                }
            ),
                ("Chơi lại", () => Deal(level, false, false)));
        }

        void OpenPopup(string title, float height, Action<RectTransform> fill, params (string label, Action action)[] buttons)
        {
            m_PopupOpen = true;
            m_Overlay.gameObject.SetActive(true);
            m_Overlay.SetAsLastSibling();
            Place(m_Panel, 35f, (780f - height) * 0.5f, 320f, height);
            m_PopupTitle.text = title;
            Place(m_PopupTitle.rectTransform, 16f, 14f, 288f, 40f);

            ClearChildren(m_PopupContent);
            fill?.Invoke(m_PopupContent);

            float buttonTop = height - 16f - buttons.Length * 54f;
            Place(m_PopupScroll, 16f, 58f, 288f, Mathf.Max(48f, buttonTop - 66f));
            Place(m_PopupButtons, 16f, buttonTop, 288f, buttons.Length * 54f);
            ClearChildren(m_PopupButtons);
            for (int i = 0; i < buttons.Length; i++)
            {
                Action action = buttons[i].action;
                var rect = CreateRect("Choice" + i, m_PopupButtons);
                Place(rect, 0f, i * 54f, 288f, 48f);
                var image = AddImage(rect, Sprite(i == 0 ? "Art/UI/btn_wide_green.png" : "Art/UI/btn_wide_amber.png"), SpriteFit.Sliced);
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => StartCoroutine(Defer(action)));
                var label = CreateRect("Label", rect);
                Place(label, 8f, 4f, 272f, 40f);
                AddText(label, buttons[i].label, 18f, Color.white, m_UiFont, TextAlignmentOptions.Center);
            }

            Canvas.ForceUpdateCanvases();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(m_PopupContent);
            m_Scroll.verticalNormalizedPosition = 1f;
        }

        IEnumerator Defer(Action action)
        {
            ClosePopup();
            yield return null;
            action?.Invoke();
        }

        void ClosePopup()
        {
            m_PopupOpen = false;
            if (m_Overlay != null)
                m_Overlay.gameObject.SetActive(false);
        }

        void AddBody(RectTransform parent, string text)
        {
            var rect = CreateRect("Body", parent);
            var label = AddText(rect, text, 15f, c_Ink, m_UiFont, TextAlignmentOptions.TopLeft);
            label.lineSpacing = 4f;
            int lines = 1 + text.Length / 32;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    lines++;
            }

            var element = rect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.minHeight = 28f;
            element.preferredHeight = Mathf.Max(28f, lines * 24f);
        }

        void AddWordButton(RectTransform parent, PlayingCard card)
        {
            WordData word = m_Session.WordOf(card);
            var rect = CreateRect(word.label, parent);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(1f, 0.98f, 0.94f, 1f);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            int topicId = card.Topic;
            string label = word.label;
            button.onClick.AddListener(() => StartCoroutine(Defer(() => ShowDetail(topicId, label))));
            var element = rect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.minHeight = 42f;
            element.preferredHeight = 42f;
            var emoji = CreateRect("Emoji", rect);
            Place(emoji, 6f, 5f, 32f, 32f);
            AddImage(emoji, Sprite(word.emojiSprite), SpriteFit.Aspect);
            var text = CreateRect("Label", rect);
            Place(text, 44f, 0f, 230f, 42f);
            AddText(text, word.label, 16f, c_Label, m_CardFont, TextAlignmentOptions.Left);
        }

        void Toast(string message)
        {
            m_ToastText.text = message;
            m_ToastGroup.alpha = 1f;
            m_ToastUntil = Time.unscaledTime + 1.6f;
        }

        void Mark(UnityEngine.UI.Outline outline)
        {
            if (outline == null)
                return;
            outline.enabled = true;
            m_HintMarks.Add(outline);
        }

        void ClearHint()
        {
            for (int i = 0; i < m_HintMarks.Count; i++)
            {
                if (m_HintMarks[i] != null)
                    m_HintMarks[i].enabled = false;
            }

            m_HintMarks.Clear();
            m_HintUntil = 0f;
        }

        #endregion

        #region Widgets

        Sprite Sprite(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
                return null;
            m_Sprites.TryGetValue(relativePath, out Sprite sprite);
            return sprite;
        }

        bool ScreenToHtml(Vector2 screen, Camera eventCamera, out float x, out float y)
        {
            if (m_Board == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Board, screen, eventCamera, out Vector2 local))
            {
                x = 0f;
                y = 0f;
                return false;
            }

            x = local.x;
            y = -local.y;
            return true;
        }

        static float ColumnX(int index) => 12f + index * 75f;
        static float SlotX(int index) => 12f + index * 121f;

        static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void PlaceCenter(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + width * 0.5f, -(y + height * 0.5f));
            rect.sizeDelta = new Vector2(width, height);
        }

        static UnityEngine.UI.Image AddImage(RectTransform rect, Sprite sprite, SpriteFit fit)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = fit == SpriteFit.Aspect;
            image.type = fit == SpriteFit.Sliced && sprite != null && sprite.border.sqrMagnitude > 0.01f
                ? UnityEngine.UI.Image.Type.Sliced
                : UnityEngine.UI.Image.Type.Simple;
            return image;
        }

        TextMeshProUGUI AddText(RectTransform rect, string text, float size, Color color, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font != null ? font : m_UiFont;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        TextMeshProUGUI AddLabel(Transform parent, string text, float x, float y, float width, float height, float size, Color color, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            var rect = CreateRect("Label", parent);
            Place(rect, x, y, width, height);
            return AddText(rect, text, size, color, font, alignment);
        }

        static void AddShadow(GameObject target, Color color, Vector2 distance)
        {
            var shadow = target.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
            shadow.useGraphicAlpha = true;
        }

        static UnityEngine.UI.Outline AddOutline(GameObject target)
        {
            var outline = target.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = c_Hint;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;
            return outline;
        }

        static void ClearChildren(RectTransform rect)
        {
            for (int i = rect.childCount - 1; i >= 0; i--)
            {
                Transform child = rect.GetChild(i);
                child.SetParent(null);
                Destroy(child.gameObject);
            }
        }

        #endregion

        sealed class CardView
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Face;
            public UnityEngine.UI.Image Emoji;
            public TextMeshProUGUI Label;
            public UnityEngine.UI.Shadow Shadow;
            public UnityEngine.UI.Outline Outline;
            public Vector2 Shown;
            public Vector2 Target;
            public int Z;
        }

        sealed class SlotView
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Plate;
            public UnityEngine.UI.Image Icon;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Count;
            public UnityEngine.UI.Image Picture;
            public TextMeshProUGUI Done;
            public UnityEngine.UI.Outline Outline;
        }

        sealed class CharacterView
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Image;
            public CanvasGroup Group;
            public Vector2 Home;
        }

        enum SpriteFit
        {
            Stretch,
            Aspect,
            Sliced
        }
    }

    public sealed class BuuCucPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        BuuCucGame m_Game;

        public void Init(BuuCucGame game) => m_Game = game;
        public void OnPointerDown(PointerEventData eventData) => m_Game.HandleDown(eventData);
        public void OnBeginDrag(PointerEventData eventData) { }
        public void OnDrag(PointerEventData eventData) => m_Game.HandleDrag(eventData);
        public void OnPointerUp(PointerEventData eventData) => m_Game.HandleUp(eventData);
        public void OnEndDrag(PointerEventData eventData) => m_Game.HandleUp(eventData);
    }
}
