using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QueenPuzzle
{
    /// <summary>
    /// Displays saved puzzle JSON files inside a Unity Scroll View.
    /// Attach this to an empty GameObject and assign the Scroll View Content transform.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SavedPuzzleListView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] RectTransform contentRoot;
        [SerializeField] QueenPuzzleGridView gridView;
        [SerializeField] Button refreshButton;
        [SerializeField] TMP_InputField levelNumberInput;
        [SerializeField] TMP_FontAsset uiFont;

        [Header("Style")]
        [SerializeField] float rowHeight = 104f;
        [SerializeField] Color rowColor = new Color(1f, 1f, 1f, 0.12f);
        [SerializeField] Color buttonColor = new Color(1f, 1f, 1f, 0.85f);

        void Awake()
        {
            if (refreshButton != null)
                refreshButton.onClick.AddListener(RefreshList);
        }

        void Start()
        {
            RefreshList();
        }

        void OnDestroy()
        {
            if (refreshButton != null)
                refreshButton.onClick.RemoveListener(RefreshList);
        }

        public void RefreshList()
        {
            if (contentRoot == null)
                return;

            ClearRows();
            EnsureContentLayout();

            List<PuzzleData> maps = PuzzleStorage.LoadAll();
            for (int i = 0; i < maps.Count; i++)
                AddRow(maps[i]);
        }

        public void ShowLevelNumberFor(PuzzleData data)
        {
            if (levelNumberInput == null)
                return;

            if (data != null && data.isUsedInGame && data.assignedLevelNumber > 0)
                levelNumberInput.SetTextWithoutNotify(data.assignedLevelNumber.ToString(CultureInfo.InvariantCulture));
            else
                levelNumberInput.SetTextWithoutNotify(string.Empty);
        }

        void AddRow(PuzzleData data)
        {
            var row = new GameObject(data.mapName, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            row.transform.SetParent(contentRoot, false);

            var rowRt = (RectTransform)row.transform;
            rowRt.sizeDelta = new Vector2(0f, rowHeight);
            var rowLayoutElement = row.AddComponent<LayoutElement>();
            rowLayoutElement.preferredHeight = rowHeight;
            rowLayoutElement.minHeight = rowHeight;

            var rowImage = row.GetComponent<Image>();
            rowImage.color = rowColor;

            var layout = row.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 2f;
            layout.padding = new RectOffset(6, 6, 4, 4);

            TextMeshProUGUI label = CreateText(row.transform, data.DisplayLine);
            var labelLayout = label.gameObject.AddComponent<LayoutElement>();
            labelLayout.preferredHeight = 24f;
            labelLayout.minHeight = 22f;

            Transform buttonRow = CreateButtonRow(row.transform);

            Button load = CreateButton(buttonRow, "Load");
            load.onClick.AddListener(() =>
            {
                if (gridView != null)
                    gridView.ShowSavedPuzzle(data);
            });

            Button use = CreateButton(buttonRow, "Use");
            use.onClick.AddListener(() =>
            {
                if (!TryReadLevelNumber(out int levelNumber))
                    return;

                PuzzleStorage.MarkUsed(data, levelNumber);
                ShowLevelNumberFor(data);
                RefreshList();
            });

            Button unused = CreateButton(buttonRow, "Unused");
            unused.onClick.AddListener(() =>
            {
                PuzzleStorage.MarkUnused(data);
                ShowLevelNumberFor(data);
                RefreshList();
            });

            Button delete = CreateButton(buttonRow, "Delete");
            delete.onClick.AddListener(() =>
            {
                PuzzleStorage.Delete(data);
                RefreshList();
            });
        }

        Transform CreateButtonRow(Transform parent)
        {
            var go = new GameObject("ButtonRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(0f, 28f);

            var layoutElement = go.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 28f;
            layoutElement.minHeight = 26f;

            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.spacing = 4f;

            return go.transform;
        }

        TextMeshProUGUI CreateText(Transform parent, string text)
        {
            var go = new GameObject("MapInfo", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.fontSize = 13f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 13f;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.color = Color.white;
            if (uiFont != null)
                tmp.font = uiFont;
            return tmp;
        }

        Button CreateButton(Transform parent, string text)
        {
            var go = new GameObject(text + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(72f, 24f);

            var layout = go.AddComponent<LayoutElement>();
            layout.preferredWidth = 72f;
            layout.minWidth = 58f;
            layout.preferredHeight = 24f;
            layout.minHeight = 22f;

            var image = go.GetComponent<Image>();
            image.color = buttonColor;

            var button = go.GetComponent<Button>();
            var label = CreateText(go.transform, text);
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.black;
            label.enableAutoSizing = false;
            label.fontSize = 11f;

            var labelRt = (RectTransform)label.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            return button;
        }

        bool TryReadLevelNumber(out int levelNumber)
        {
            levelNumber = 0;
            if (levelNumberInput == null)
                return false;

            return int.TryParse(levelNumberInput.text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out levelNumber) &&
                levelNumber > 0;
        }

        void EnsureContentLayout()
        {
            var layout = contentRoot.GetComponent<VerticalLayoutGroup>();
            if (layout == null)
                layout = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();

            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 4f;

            var fitter = contentRoot.GetComponent<ContentSizeFitter>();
            if (fitter == null)
                fitter = contentRoot.gameObject.AddComponent<ContentSizeFitter>();

            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        void ClearRows()
        {
            for (int i = contentRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = contentRoot.GetChild(i);
                if (child == transform)
                    continue;

                Destroy(child.gameObject);
            }
        }
    }
}
