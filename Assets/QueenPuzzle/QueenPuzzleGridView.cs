using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QueenPuzzle
{
    /// <summary>
    /// Reads UI input, generates a puzzle, draws the grid, and updates difficulty text.
    /// Attach this component to an empty GameObject and wire the UI references in the Inspector.
    /// Uses TextMeshPro (TMP) input fields/text.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QueenPuzzleGridView : MonoBehaviour
    {
        const int MaxAttemptsPerButtonClick = 10;

        [Header("Input (TMP)")]
        [SerializeField] TMP_InputField widthInput;
        [SerializeField] TMP_InputField heightInput;
        [SerializeField] TMP_InputField regionCountInput;
        [SerializeField] Button generateButton;
        [SerializeField] Button saveButton;
        [SerializeField] Button debugButton;
        [SerializeField] SavedPuzzleListView savedPuzzleListView;
        [Tooltip("Leave empty to always use Random. Option order: Random, Normal, Hard (values 0-2).")]
        [SerializeField] TMP_Dropdown targetDifficultyDropdown;
        [Tooltip("Maximum attempts to find a puzzle matching the selected difficulty.")]
        [SerializeField] [Min(1)] int maxDifficultyAttempts = 10;

        [Header("Output (TMP)")]
        [SerializeField] TextMeshProUGUI difficultyText;
        [SerializeField] TextMeshProUGUI detailText;
        [SerializeField] RectTransform gridRoot;
        [Tooltip("Optional TMP font asset for difficulty/detail/dropdown text.")]
        [SerializeField] TMP_FontAsset uiFont;
        [Tooltip("If 0, keep the scene's current difficulty text size. Example: 28")]
        [SerializeField] [Min(0)] float difficultyFontSize;
        [Tooltip("If 0, keep the scene's current detail text size. Example: 22")]
        [SerializeField] [Min(0)] float detailFontSize;

        [Header("Display")]
        [SerializeField] bool showSolutionQueens = true;
        [SerializeField] float cellSpacing = 2f;
        [Tooltip("Assign a crown/queen PNG sprite to use an image marker. Leave empty to use the fallback text symbol.")]
        [SerializeField] Sprite queenSprite;
        [Tooltip("How much of each cell the queen sprite fills (0.45-1).")]
        [SerializeField] [Range(0.45f, 1f)] float queenSpriteFill = 0.72f;
        [Tooltip("Sprite for pre-filled/fixed queens. Leave empty to draw a square marker.")]
        [SerializeField] Sprite fixedQueenSprite;
        [Tooltip("How much of each cell the fixed queen sprite/square fills (0.45-1).")]
        [SerializeField] [Range(0.45f, 1f)] float fixedQueenSpriteFill = 0.8f;
        [Tooltip("Used only when no sprite is assigned. If the font lacks the queen glyph it may show as a square.")]
        [SerializeField] TMP_FontAsset queenFontAsset;

        QueenPuzzleLevel _current;
        PuzzleDifficultyTier _currentTier;
        DifficultyEstimator.DifficultyReport _currentReport;
        bool _showDebugDetails;
        string _statusMessage;
        string _debugNote;
        GridLayoutGroup _layout;

        static string TierEnglish(PuzzleDifficultyTier tier) =>
            tier switch
            {
                PuzzleDifficultyTier.Normal => "Normal",
                PuzzleDifficultyTier.Hard => "Hard",
                _ => "?"
            };

        void Awake()
        {
            ApplyUiFont();
            ApplyTextSizing();
            EnsureDifficultyDropdown();
            if (generateButton != null)
                generateButton.onClick.AddListener(OnGenerateClicked);
            if (saveButton != null)
                saveButton.onClick.AddListener(OnSaveClicked);
            if (debugButton != null)
                debugButton.onClick.AddListener(ToggleDebugDetails);

            EnsureLayout();
        }

        void EnsureDifficultyDropdown()
        {
            if (targetDifficultyDropdown == null) return;

            int currentValue = Mathf.Clamp(targetDifficultyDropdown.value, 0, 2);
            targetDifficultyDropdown.ClearOptions();
            targetDifficultyDropdown.options.Add(new TMP_Dropdown.OptionData("Random"));
            targetDifficultyDropdown.options.Add(new TMP_Dropdown.OptionData("Normal"));
            targetDifficultyDropdown.options.Add(new TMP_Dropdown.OptionData("Hard"));
            targetDifficultyDropdown.SetValueWithoutNotify(currentValue);
            targetDifficultyDropdown.RefreshShownValue();

            if (uiFont != null)
            {
                if (targetDifficultyDropdown.captionText != null)
                    targetDifficultyDropdown.captionText.font = uiFont;
                if (targetDifficultyDropdown.itemText != null)
                    targetDifficultyDropdown.itemText.font = uiFont;
            }
        }

        void ApplyUiFont()
        {
            if (uiFont == null) return;
            if (difficultyText != null)
                difficultyText.font = uiFont;
            if (detailText != null)
                detailText.font = uiFont;
            if (targetDifficultyDropdown != null)
            {
                if (targetDifficultyDropdown.captionText != null)
                    targetDifficultyDropdown.captionText.font = uiFont;
                if (targetDifficultyDropdown.itemText != null)
                    targetDifficultyDropdown.itemText.font = uiFont;
            }
        }

        void ApplyTextSizing()
        {
            if (difficultyText != null && difficultyFontSize > 0f)
            {
                difficultyText.enableAutoSizing = false;
                difficultyText.fontSize = difficultyFontSize;
            }

            if (detailText != null && detailFontSize > 0f)
            {
                detailText.enableAutoSizing = false;
                detailText.fontSize = detailFontSize;
            }
        }

        void OnDestroy()
        {
            if (generateButton != null)
                generateButton.onClick.RemoveListener(OnGenerateClicked);
            if (saveButton != null)
                saveButton.onClick.RemoveListener(OnSaveClicked);
            if (debugButton != null)
                debugButton.onClick.RemoveListener(ToggleDebugDetails);
        }

        void EnsureLayout()
        {
            if (gridRoot == null) return;
            _layout = gridRoot.GetComponent<GridLayoutGroup>();
            if (_layout == null)
                _layout = gridRoot.gameObject.AddComponent<GridLayoutGroup>();
            _layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            _layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            _layout.childAlignment = TextAnchor.UpperLeft;
            _layout.spacing = new Vector2(cellSpacing, cellSpacing);
            _layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        }

        void OnGenerateClicked()
        {
            if (!TryReadInt(widthInput, 1, 32, out int width, out string e1))
            {
                SetError(e1);
                return;
            }

            if (!TryReadInt(heightInput, 1, 32, out int height, out string e2))
            {
                SetError(e2);
                return;
            }

            if (!TryReadInt(regionCountInput, 1, width * height, out int regions, out string e3))
            {
                SetError(e3);
                return;
            }

            var target = ReadTargetDifficulty();
            int maxFixedQueens = MaxFixedQueensForTarget(target);
            QueenPuzzleLevel level = null;
            PuzzleDifficultyTier tier = default;
            DifficultyEstimator.DifficultyReport report = null;
            string genErr = null;
            bool matchedTarget = false;
            int attemptLimit = Mathf.Clamp(maxDifficultyAttempts, 1, MaxAttemptsPerButtonClick);

            for (int attempt = 0; attempt < attemptLimit; attempt++)
            {
                int seed = Random.Range(int.MinValue, int.MaxValue);
                RegionGrowthStyle growthStyle = GrowthStyleForTarget(target);
                if (!QueenPuzzleLevelGenerator.TryGenerate(width, height, regions, seed, maxFixedQueens, growthStyle, out var cand, out string err))
                {
                    genErr = err;
                    continue;
                }

                genErr = null;
                report = DifficultyEstimator.Analyze(cand);
                tier = report.Tier;

                if (PuzzleStorage.ContainsLevel(cand))
                {
                    genErr = "Rejected: this puzzle already exists in saved maps.";
                    continue;
                }

                if (cand.FixedQueenCount > maxFixedQueens)
                {
                    genErr = $"Rejected: fixed queen count {cand.FixedQueenCount} exceeds limit {maxFixedQueens}.";
                    continue;
                }

                level = cand;

                if (target == QueenPuzzleTargetDifficulty.Random || TierMatchesTarget(tier, target))
                {
                    matchedTarget = true;
                    break;
                }
            }

            if (level == null)
            {
                SetError(genErr ?? "Generation failed. Check the input values.");
                return;
            }

            _statusMessage = !matchedTarget && target != QueenPuzzleTargetDifficulty.Random
                ? $"Note: Could not hit target in {attemptLimit} tries; showing last generated map."
                : null;

            _current = level;
            _currentTier = tier;
            _currentReport = report;
            _debugNote = level.PartitionNote;
            UpdateLevelNumberInput(null);

            if (difficultyText != null)
            {
                string tierStr = TierEnglish(tier);
                if (target == QueenPuzzleTargetDifficulty.Random)
                {
                    difficultyText.text = $"Difficulty: {tierStr} (random)";
                }
                else
                {
                    string want = target.ToString();
                    difficultyText.text = $"Difficulty: {tierStr} (wanted: {want})";
                }
            }

            if (detailText != null)
                RenderDetailText();

            RebuildGridVisual();
        }

        void OnSaveClicked()
        {
            if (_current == null)
            {
                SetError("Generate or load a puzzle before saving.");
                return;
            }

            PuzzleData saved = PuzzleStorage.Save(_current, _currentTier);
            if (saved == null)
            {
                _statusMessage = "This puzzle is already saved, so it was not saved again.";
                RenderDetailText();
                return;
            }

            _statusMessage = $"Saved: {saved.DisplayLine}";
            RenderDetailText();
            UpdateLevelNumberInput(saved);

            RefreshSavedPuzzleList();
        }

        void RefreshSavedPuzzleList()
        {
            if (savedPuzzleListView == null)
                savedPuzzleListView = FindObjectOfType<SavedPuzzleListView>();

            if (savedPuzzleListView != null)
                savedPuzzleListView.RefreshList();
        }

        void UpdateLevelNumberInput(PuzzleData data)
        {
            if (savedPuzzleListView == null)
                savedPuzzleListView = FindObjectOfType<SavedPuzzleListView>();

            if (savedPuzzleListView != null)
                savedPuzzleListView.ShowLevelNumberFor(data);
        }

        public void ShowSavedPuzzle(PuzzleData data)
        {
            if (data == null)
                return;

            _current = data.ToLevel();
            _currentTier = ParseTier(data.difficulty);
            _currentReport = DifficultyEstimator.Analyze(_current);
            _statusMessage = $"Loaded: {data.DisplayLine}";
            _debugNote = _current.PartitionNote;
            UpdateLevelNumberInput(data);

            if (difficultyText != null)
                difficultyText.text = $"Difficulty: {data.difficulty} (saved)";

            RenderDetailText();

            RebuildGridVisual();
        }

        public void ToggleDebugDetails()
        {
            _showDebugDetails = !_showDebugDetails;
            RenderDetailText();
        }

        void RenderDetailText()
        {
            if (detailText == null)
                return;

            if (_currentReport == null)
            {
                detailText.text = _statusMessage ?? string.Empty;
                return;
            }

            detailText.text = DifficultyEstimator.FormatSummary(_currentReport);

            if (!string.IsNullOrEmpty(_statusMessage))
                detailText.text += "\n\n" + _statusMessage;

            if (_showDebugDetails)
            {
                detailText.text += "\n\n[Debug]\n" + DifficultyEstimator.FormatDebug(_currentReport);
                if (!string.IsNullOrEmpty(_debugNote))
                    detailText.text += "\n\n" + _debugNote;
            }
        }

        static PuzzleDifficultyTier ParseTier(string difficulty)
        {
            if (difficulty == "Hard")
                return PuzzleDifficultyTier.Hard;

            return PuzzleDifficultyTier.Normal;
        }

        QueenPuzzleTargetDifficulty ReadTargetDifficulty()
        {
            if (targetDifficultyDropdown == null)
                return QueenPuzzleTargetDifficulty.Random;
            int v = Mathf.Clamp(targetDifficultyDropdown.value, 0, 2);
            return (QueenPuzzleTargetDifficulty)v;
        }

        static bool TierMatchesTarget(PuzzleDifficultyTier tier, QueenPuzzleTargetDifficulty target) =>
            target switch
            {
                QueenPuzzleTargetDifficulty.Normal => tier == PuzzleDifficultyTier.Normal,
                QueenPuzzleTargetDifficulty.Hard => tier == PuzzleDifficultyTier.Hard,
                _ => true
            };

        static int MaxFixedQueensForTarget(QueenPuzzleTargetDifficulty target) =>
            target switch
            {
                QueenPuzzleTargetDifficulty.Hard => 4,
                QueenPuzzleTargetDifficulty.Random => 4,
                _ => 4
            };

        static RegionGrowthStyle GrowthStyleForTarget(QueenPuzzleTargetDifficulty target) =>
            target switch
            {
                QueenPuzzleTargetDifficulty.Normal => RegionGrowthStyle.Normal,
                QueenPuzzleTargetDifficulty.Hard => RegionGrowthStyle.Hard,
                _ => RegionGrowthStyle.Random
            };

        void SetError(string message)
        {
            _currentReport = null;
            _statusMessage = null;
            _debugNote = null;
            if (difficultyText != null)
                difficultyText.text = "Difficulty: -";
            if (detailText != null)
                detailText.text = message ?? string.Empty;
            ClearCells();
        }

        void ClearCells()
        {
            if (gridRoot == null) return;
            for (int i = gridRoot.childCount - 1; i >= 0; i--)
                Destroy(gridRoot.GetChild(i).gameObject);
        }

        void RebuildGridVisual()
        {
            ClearCells();
            if (gridRoot == null || _current == null) return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(gridRoot);

            EnsureLayout();
            int w = _current.Width;
            int h = _current.Height;
            _layout.constraintCount = w;

            float availW = Mathf.Max(1f, gridRoot.rect.width - _layout.padding.horizontal);
            float availH = Mathf.Max(1f, gridRoot.rect.height - _layout.padding.vertical);
            float cellW = (availW - cellSpacing * (w - 1)) / w;
            float cellH = (availH - cellSpacing * (h - 1)) / h;
            float side = Mathf.Max(8f, Mathf.Floor(Mathf.Min(cellW, cellH)));
            _layout.cellSize = new Vector2(side, side);

            int totalRegions = MaxRegionId(_current.RegionIds) + 1;
            TMP_FontAsset queenFont = queenFontAsset != null ? queenFontAsset : TMP_Settings.defaultFontAsset;

            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    var cell = new GameObject($"Cell_{r}_{c}", typeof(RectTransform), typeof(Image));
                    cell.transform.SetParent(gridRoot, false);
                    var img = cell.GetComponent<Image>();
                    int rid = _current.GetRegion(r, c);
                    img.color = RegionColor(rid, totalRegions);

                    if (_current.IsInitialFixedQueen(r, c))
                    {
                        AddFixedQueenMarker(cell.transform, fixedQueenSprite, fixedQueenSpriteFill);
                    }
                    else if (showSolutionQueens && _current.IsQueen(r, c))
                    {
                        AddQueenMarker(cell.transform, queenSprite, queenSpriteFill, queenFont);
                    }
                }
            }
        }

        static void AddFixedQueenMarker(Transform cell, Sprite sprite, float spriteFill)
        {
            float m = (1f - Mathf.Clamp01(spriteFill)) * 0.5f;
            var q = new GameObject("FixedQueen", typeof(RectTransform), typeof(Image));
            q.transform.SetParent(cell, false);
            var rt = (RectTransform)q.transform;
            rt.anchorMin = new Vector2(m, m);
            rt.anchorMax = new Vector2(1f - m, 1f - m);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = q.GetComponent<Image>();
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.preserveAspect = true;
                img.color = Color.white;
            }
            else
            {
                // Fallback requested by the user: a visible square when no fixed-queen resource is assigned.
                img.color = new Color(0.05f, 0.05f, 0.05f, 0.9f);
            }
        }

        static void AddQueenMarker(Transform cell, Sprite sprite, float spriteFill, TMP_FontAsset fontFallback)
        {
            float m = (1f - Mathf.Clamp01(spriteFill)) * 0.5f;

            if (sprite != null)
            {
                var q = new GameObject("Queen", typeof(RectTransform), typeof(Image));
                q.transform.SetParent(cell, false);
                var rt = (RectTransform)q.transform;
                rt.anchorMin = new Vector2(m, m);
                rt.anchorMax = new Vector2(1f - m, 1f - m);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                var queenImg = q.GetComponent<Image>();
                queenImg.sprite = sprite;
                queenImg.preserveAspect = true;
                queenImg.raycastTarget = false;
                queenImg.color = Color.white;
                return;
            }

            var tgo = new GameObject("Queen", typeof(RectTransform), typeof(TextMeshProUGUI));
            tgo.transform.SetParent(cell, false);
            var trt = (RectTransform)tgo.transform;
            trt.anchorMin = new Vector2(m, m);
            trt.anchorMax = new Vector2(1f - m, 1f - m);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var txt = tgo.GetComponent<TextMeshProUGUI>();
            txt.text = "♛";
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 6;
            txt.fontSizeMax = 120;
            txt.color = new Color(0.08f, 0.08f, 0.08f, 0.92f);
            if (fontFallback != null)
                txt.font = fontFallback;
        }

        static int MaxRegionId(int[] ids)
        {
            int m = 0;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] > m) m = ids[i];
            return m;
        }

        static Color RegionColor(int regionId, int totalRegions)
        {
            float hue = (regionId * 0.6180339887f) % 1f;
            float sat = 0.48f + 0.12f * (1f - Mathf.Clamp01(totalRegions / 48f));
            float val = 0.88f + 0.08f * Mathf.Clamp01(regionId / (float)Mathf.Max(1, totalRegions));
            return Color.HSVToRGB(hue, sat, val);
        }

        static bool TryReadInt(TMP_InputField field, int min, int max, out int value, out string error)
        {
            value = 0;
            error = null;
            if (field == null || string.IsNullOrWhiteSpace(field.text))
            {
                error = "Enter a number.";
                return false;
            }

            if (!int.TryParse(field.text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                error = "Enter a whole number.";
                return false;
            }

            if (value < min || value > max)
            {
                error = $"Enter a value from {min} to {max}.";
                return false;
            }

            return true;
        }
    }
}
