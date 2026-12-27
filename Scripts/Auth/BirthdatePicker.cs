using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Auth
{
    /// <summary>
    /// "When were you born?": a parchment calendar for the registration form, so a birthday is tapped rather
    /// than typed. Year and month are stepped with the gold arrows, the day is tapped in the grid, and the
    /// chosen date is written back to the input field as YYYY-MM-DD (what the backend already expects).
    /// Future days cannot be picked. Built from code with the shared art in Resources/Achievements/AchievementArt.
    /// </summary>
    public class BirthdatePicker : MonoBehaviour
    {
        private static BirthdatePicker current;
        public static bool IsOpen => current != null && current.gameObject.activeSelf;

        /// <summary>Opens the calendar for an input field. Its text is used as the starting date when valid.</summary>
        public static bool Show(TMP_InputField field)
        {
            if (field == null || AchievementArt.Instance == null) return false;
            if (current == null) Create();
            current.Open(field);
            return true;
        }

        private static void Create()
        {
            var go = new GameObject("BirthdatePicker", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 880;   // above the registration board
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<BirthdatePicker>();
            go.SetActive(false);
        }

        // ── layout (design units, window top-left origin) ──
        private const float WIN_W = 880f, WIN_H = 1020f;
        private const float GRID_X = 70f, GRID_Y = 340f, CELL_W = 106f, CELL_H = 92f;   // Fix_ED: a day cell 100 x 84 units (38 x 33 dp; it was 64 high = 24 dp): the header rows above moved up to make room
        private const float ScreenMargin = 16f;

        private static readonly string[] MonthNames =
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December"
        };
        private static readonly string[] DayInitials = { "S", "M", "T", "W", "T", "F", "S" };

        private AchievementArt art;
        private CanvasGroup rootGroup;
        private Image dim;
        private RectTransform fit, window;
        private TextMeshProUGUI yearLabel, monthLabel, chosenLabel;
        private readonly List<DayCell> dayCells = new List<DayCell>();
        private TMP_InputField target;
        private int year = 2005, month = 1, day = 0;
        private float time = -1f;
        private bool closing;
        private AudioSource audioSource;
        private AudioClip tick;

        private class DayCell { public RectTransform root; public Image plaque, glow; public TextMeshProUGUI label; public Button button; public int day; }

        // ─────────────────────────────────────────────────────────── open / close

        private void Open(TMP_InputField field)
        {
            target = field;
            Build();

            var today = DateTime.Today;
            if (DateTime.TryParse(field.text, out var parsed) && parsed <= today)
            {
                year = parsed.Year; month = parsed.Month; day = parsed.Day;
            }
            else
            {
                year = Mathf.Clamp(today.Year - 15, 1900, today.Year);   // a sensible page to start on for students
                month = 1; day = 0;
            }

            gameObject.SetActive(true);
            closing = false;
            time = 0f;
            rootGroup.interactable = true;
            RefreshGrid();
            Apply(0f);
            Play(0.6f);
        }

        public void Close()
        {
            if (time < 0f || closing) return;
            closing = true;
            time = 0f;
            rootGroup.interactable = false;
        }

        private void Update()
        {
            if (time < 0f) return;
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            FitToScreen();
            if (closing)
            {
                float p = Mathf.Clamp01(time / 0.14f);
                rootGroup.alpha = 1f - p;
                window.localScale = Vector3.one * Mathf.Lerp(1f, 0.95f, p);
                if (p >= 1f) { time = -1f; gameObject.SetActive(false); }
                return;
            }
            Apply(time);
        }

        private void Apply(float t)
        {
            float p = Mathf.Clamp01(t / 0.22f);
            rootGroup.alpha = 1f;
            dim.color = new Color(0f, 0f, 0f, 0.8f * Mathf.Clamp01(p * 2f));
            window.localScale = Vector3.one * Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(p));
        }

        private void FitToScreen()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 1f || area.y <= 1f) return;
            float scale = Mathf.Min(1f, (area.x - ScreenMargin * 2f) / (WIN_W + 40f), (area.y - ScreenMargin * 2f) / (WIN_H + 40f));
            fit.localScale = new Vector3(scale, scale, 1f);
        }

        // ─────────────────────────────────────────────────────────── building

        private bool built;

        private void Build()
        {
            if (built) return;
            built = true;
            art = AchievementArt.Instance;
            var root = (RectTransform)transform;
            rootGroup = gameObject.AddComponent<CanvasGroup>();

            dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.8f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);

            fit = NewRect("Fit", root);
            var windowImg = NewImage("Window", fit, null, new Color(0f, 0f, 0f, 0f));
            windowImg.raycastTarget = true;
            window = windowImg.rectTransform;
            window.sizeDelta = new Vector2(WIN_W, WIN_H);
            Lampara.UI.UiCard.Back(window);   // Fix_DQ: the universal card

            var title = NewText("Title", window, "When were you born?", 52f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(title.rectTransform, 60f, 26f, WIN_W - 120f, 66f);
            Fit(title, 34f, 52f, wrap: false);
            var rule = NewImage("Rule", window, null, art.goldRule);
            TopLeft(rule.rectTransform, WIN_W * 0.5f - 240f, 98f, 480f, 3f);

            // year and month steppers
            BuildStepper("Year", 112f, out yearLabel, step => { year = Mathf.Clamp(year + step, 1900, DateTime.Today.Year); day = 0; RefreshGrid(); });
            BuildStepper("Month", 204f, out monthLabel, step =>
            {
                month += step;
                if (month > 12) { month = 1; year = Mathf.Min(year + 1, DateTime.Today.Year); }
                else if (month < 1) { month = 12; year = Mathf.Max(year - 1, 1900); }
                day = 0;
                RefreshGrid();
            });

            // weekday header
            for (int i = 0; i < 7; i++)
            {
                var head = NewText("Day_" + i, window, DayInitials[i], 30f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
                TopLeft(head.rectTransform, GRID_X + i * CELL_W, GRID_Y - 46f, CELL_W, 40f);
            }

            // day grid: six weeks is enough for any month
            for (int row = 0; row < 6; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    var cellRoot = NewRect("Cell_" + row + "_" + col, window);
                    TopLeft(cellRoot, GRID_X + col * CELL_W, GRID_Y + row * CELL_H, CELL_W - 6f, CELL_H - 6f);
                    var glow = NewSliced("Glow", cellRoot, art.glow, new Color(1f, 0.82f, 0.32f, 1f), 2.6f);
                    Stretch(glow.rectTransform, new Vector4(-10f, -10f, -10f, -10f));
                    glow.enabled = false;
                    var plaque = NewSliced("Plaque", cellRoot, Lampara.UI.UiCard.Dark ? art.uiCard : art.cardFill, Color.white, Lampara.UI.UiCard.Dark ? 8f : 2.2f);   // Fix_DQ: dark day cells
                    Stretch(plaque.rectTransform);
                    plaque.raycastTarget = true;
                    var label = NewText("Label", cellRoot, "", 34f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
                    Stretch(label.rectTransform, new Vector4(4f, 4f, 4f, 6f));
                    var button = plaque.gameObject.AddComponent<Button>();
                    button.transition = Selectable.Transition.None;
                    var cell = new DayCell { root = cellRoot, plaque = plaque, glow = glow, label = label, button = button };
                    button.onClick.AddListener(() => Choose(cell.day));
                    plaque.gameObject.AddComponent<GlossaryPressScale>().target = cellRoot;
                    dayCells.Add(cell);
                }
            }

            chosenLabel = NewText("Chosen", window, "", 34f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(chosenLabel.rectTransform, 60f, 896f, WIN_W - 120f, 44f);   // just under the six-week grid
            chosenLabel.fontStyle = FontStyles.Italic;

            var cancel = NewPlaqueButton(window, "Cancel", 300f, 74f, Close);
            TopLeft(cancel, WIN_W * 0.5f - 150f, 944f, 300f, 74f);

            FitToScreen();
        }

        private void BuildStepper(string name, float y, out TextMeshProUGUI label, Action<int> step)
        {
            var row = NewRect("Stepper_" + name, window);
            TopLeft(row, 70f, y, WIN_W - 140f, 86f);
            if (Lampara.UI.UiCard.Dark && art.optValueBox != null)
            {
                var box = NewImage("Box", row, art.optValueBox, Color.white);   // Fix_DQ: the Options value box
                Stretch(box.rectTransform, new Vector4(140f, 8f, 140f, 8f));
            }
            else
            {
                var plaque = NewSliced("Plaque", row, art.plaqueInner, new Color(0.30f, 0.16f, 0.08f), 2.2f);
                Stretch(plaque.rectTransform, new Vector4(140f, 8f, 140f, 8f));
                var border = NewSliced("Frame", row, art.plaqueFrame, Color.white, 2.2f);
                Stretch(border.rectTransform, new Vector4(140f, 8f, 140f, 8f));
            }
            label = NewText("Value", row, "", 40f, art.parchmentText, light: true);
            Stretch(label.rectTransform, new Vector4(150f, 12f, 150f, 14f));
            Fit(label, 28f, 40f, wrap: false);
            NewArrow(row, "Previous", -(WIN_W - 140f) * 0.5f + 64f, true, () => step(-1));
            NewArrow(row, "Next", (WIN_W - 140f) * 0.5f - 64f, false, () => step(1));
        }

        private void NewArrow(RectTransform parent, string name, float x, bool flip, Action onClick)
        {
            bool brass = Lampara.UI.UiCard.Dark && art.optArrow != null;   // Fix_DQ: the Options brass arrow (drawn pointing left)
            var img = NewImage(name, parent, brass ? art.optArrow : art.arrowButton, Color.white);
            if (brass) flip = !flip;
            img.preserveAspect = true;
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(112f, 58f);
            img.rectTransform.anchoredPosition = new Vector2(x, 0f);
            Lampara.UI.HitAreaMin.On(img, 100f, 90f, 16f);   // Fix_ED: the arrow is 58 units tall; its tap area is 90 (34 dp)
            if (flip) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { onClick(); Play(0.5f); });
            img.gameObject.AddComponent<GlossaryPressScale>();
        }

        private RectTransform NewPlaqueButton(Transform parent, string text, float w, float h, Action onClick)
        {
            var root = NewRect("Button_" + text, parent);
            root.sizeDelta = new Vector2(w, h);
            var plaque = NewImage("Plaque", root, art.plaque, Color.white);
            Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            Lampara.UI.HitAreaMin.On(plaque, 0f, 105f, 12f, left: false, right: false);   // Fix_ED
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
            var label = NewText("Label", root, text, 36f, art.ink, light: false);
            Stretch(label.rectTransform, new Vector4(36f, 2f, 36f, 8f));
            Fit(label, 26f, 36f, wrap: false);
            Lampara.UI.ButtonPlate.Style(plaque, label, primary: false);
            return root;
        }

        // ─────────────────────────────────────────────────────────── the calendar

        private void RefreshGrid()
        {
            yearLabel.text = year.ToString();
            monthLabel.text = MonthNames[Mathf.Clamp(month - 1, 0, 11)];

            var first = new DateTime(year, month, 1);
            int lead = (int)first.DayOfWeek;                  // Sunday = 0, matching the header row
            int days = DateTime.DaysInMonth(year, month);
            var today = DateTime.Today;

            for (int i = 0; i < dayCells.Count; i++)
            {
                var cell = dayCells[i];
                int dayNumber = i - lead + 1;
                bool inMonth = dayNumber >= 1 && dayNumber <= days;
                bool future = inMonth && new DateTime(year, month, dayNumber) > today;
                cell.day = inMonth ? dayNumber : 0;
                cell.root.gameObject.SetActive(inMonth);
                if (!inMonth) continue;

                cell.label.text = dayNumber.ToString();
                cell.button.interactable = !future;
                bool chosen = dayNumber == day;
                cell.glow.enabled = chosen;
                cell.plaque.color = chosen ? new Color(1f, 0.93f, 0.72f) : future ? new Color(0.86f, 0.83f, 0.78f) : Color.white;
                var soft = Lampara.UI.UiCard.SoftInk;
                cell.label.color = future ? new Color(soft.r, soft.g, soft.b, 0.5f) : Lampara.UI.UiCard.Ink;
            }

            chosenLabel.text = day > 0 ? new DateTime(year, month, day).ToString("d MMMM yyyy") : "Pick a day";
        }

        private void Choose(int dayNumber)
        {
            if (dayNumber <= 0) return;
            day = dayNumber;
            RefreshGrid();
            Play(0.8f);
            if (target != null)
            {
                target.text = new DateTime(year, month, day).ToString("yyyy-MM-dd");   // the format the backend stores
                target.onEndEdit?.Invoke(target.text);
            }
            Close();
        }

        // ─────────────────────────────────────────────────────────── misc

        private void Play(float volumeScale)
        {
            if (tick == null) tick = GlossarySfx.Rustle(0.16f);
            if (audioSource == null)
            {
                audioSource = NewAudio(gameObject);
                GameAudio.Route(audioSource, AudioCategory.Sfx);
            }
            audioSource.PlayOneShot(tick, (art != null ? art.volume : 0.8f) * volumeScale);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
