using TMPro;
using UnityEngine;

namespace Lampara.Achievements
{
    /// <summary>
    /// Art, fonts and sounds shared by the Achievements screen and its notifications.
    /// Lives at Resources/Achievements/AchievementArt so both can be built from code in any scene.
    /// </summary>
    [CreateAssetMenu(menuName = "LAMPARA/Achievement Art", fileName = "AchievementArt")]
    public class AchievementArt : ScriptableObject
    {
        private static AchievementArt instance;
        public static AchievementArt Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<AchievementArt>("Achievements/AchievementArt");
                return instance;
            }
        }

        [Header("Board")]
        public Sprite board;              // Quest Map parchment board (cropped)
        public Sprite titleRibbon;
        public Sprite bookmark;
        public Sprite closeButton;
        public Sprite arrowButton;        // gold plaque with a play triangle (Options selectors; flipped for "previous")
        public Sprite diamond;

        [Header("Cards and tabs")]
        public Sprite card;               // 9-sliced parchment card with gold corners (older look)
        public Sprite cardFill;           // light parchment, 9-sliced
        public Sprite cardFrame;          // ornate gold frame with curled corners, 9-sliced
        public Sprite plaqueFrame;        // gold frame with pointed ends (tabs, progress bars), 9-sliced
        public Sprite plaqueInner;        // the opening of plaqueFrame (same size and slicing), for bar tracks
        public Sprite woodFill;           // dark wood behind the tab frames
        public Sprite wash;               // soft-edged cream wash that lightens the board
        public Sprite plaque;             // the old Quest Map plaque (a fallback since Fix_DD: buttons and tabs use the plates below)
        // Fix_DD: the button plates (dark-card style, 760 x 196, 9-sliced; see UI/ButtonPlate.cs)
        public Sprite buttonPrimary;      // the main action of a screen (warmer face)
        public Sprite buttonPrimaryPressed;
        public Sprite buttonSecondary;    // every other button
        public Sprite buttonSecondaryPressed;
        public Sprite buttonDisabled;     // a button switched off
        // Fix_DE: the sign-in page keeps the darker plate of Fix_DD (Create Account, Cancel); everywhere else is lighter
        public Sprite buttonSecondaryAuth;
        public Sprite buttonSecondaryAuthPressed;
        public Sprite glow;               // 9-sliced soft glow
        public Sprite pill;               // 9-sliced dark pill with gold rim
        public Sprite nuevoRibbon;
        public Sprite checkSeal;
        public Sprite lockIcon;
        public Sprite barFrame;
        public Sprite barFill;
        public Sprite badgeSeal;

        [Header("Medals (by tier)")]
        public Sprite medalBronze;
        public Sprite medalSilver;
        public Sprite medalGold;
        public Sprite medalLocked;

        [Header("Notifications")]
        public Sprite toastPlaque;
        public Sprite rays;

        [Header("Dark Achievements screen (Fix_DJ; empty = the parchment look)")]
        public Sprite achBoard;           // dark board with a faint laurel (1669:877)
        public Sprite achCard;            // earned card, exactly 624 x 232 in the list
        public Sprite achCardLocked;      // the same card, locked (dull bronze frame)
        public Sprite achDetail;          // the detail window (1000 x 700)
        public Sprite achToast;           // the "Achievement Unlocked" plaque (880 x 172)
        public Sprite achCheck;           // gold check seal on an earned card
        public Sprite achLock;            // padlock on a locked card (the Quest Map padlock)
        public Sprite medalBronzeDark;    // medals with a plain centre for the relief icon
        public Sprite medalSilverDark;
        public Sprite medalGoldDark;
        public Sprite medalLockedDark;
        public Color achTitle = new Color(0.949f, 0.851f, 0.627f);   // F2D9A0
        public Color achText = new Color(0.918f, 0.859f, 0.722f);    // EADBB8
        public Color achSoft = new Color(0.788f, 0.659f, 0.416f);    // C9A86A

        /// <summary>True when the dark Achievements art is set (Fix_DJ).</summary>
        public bool DarkScreen => achBoard != null && achCard != null;

        [Header("Options Brass Control Panel (Fix_DP; empty = the parchment Options)")]
        public Sprite optBoard;           // 1800 x 946: harbour band y 15..145, tab column x 28..455, row panel x 480..1770 / y 160..915
        public Sprite optRow;             // setting row panel, 9-sliced (border 48 px at 2x)
        public Sprite optTab;             // tab button 272 x 70 (2x art, drawn 360 x 92)
        public Sprite optTabSelected;     // the same tab in gold: the open tab
        public Sprite optSliderTrack;     // slider groove 560 x 30, 9-sliced ends
        public Sprite optSliderFill;      // gold fill inside the groove, 9-sliced ends
        public Sprite optSliderKnob;      // brass knob 72 x 72
        public Sprite optArrow;           // choice arrow 86 x 78, points LEFT (mirrored for the right one)
        public Sprite optValueBox;        // choice value box 380 x 80

        [Header("Universal card (Fix_DQ; empty = the parchment cards)")]
        public Sprite uiCard;             // every notice/prompt/picker card: the Options row panel (9-sliced, dark wood, thin gold edge)

        [Header("In-quest HUD (Fix_DW, Codex T-017; empty = the old look)")]
        public Sprite hudBand;            // dialogue band (stretched to the screen width, ~330 high)
        public Sprite hudNamePlate;       // speaker name plate on the band's top edge (9-sliced)
        public Sprite hudAnswer;          // answer card (the Book's BK_Card, 9-sliced)
        public Sprite hudAnswerGold;      // the chosen answer (same outline)
        public Sprite hudCheck;           // check mark on the chosen answer
        public Sprite hudGauge;           // suspicion gauge tube (9-sliced from the caps)
        public Sprite hudGaugeFill;       // neutral light fill, tinted green / amber / red by the meter
        public Sprite hudGaugeLamp;       // small lamp at the gauge's left end
        public Sprite hudPause, hudPausePressed;   // round pause button
        public Sprite hudMenuRow, hudMenuRowHot;   // pause-menu rows (9-sliced)
        public Sprite hudIconResume, hudIconSave, hudIconOptions, hudIconQuit;
        public Sprite hudTitlePlaque, hudPlacePlaque;   // title card plaques (9-sliced)

        /// <summary>True when the in-quest HUD art is set (Fix_DW).</summary>
        public bool QuestHud => hudBand != null && hudAnswer != null && hudAnswerGold != null && hudGauge != null && hudGaugeFill != null && hudPause != null;
        // AR screens (Fix_DX, concept A "Brass Plaques"): the instruction / header plaque (9-sliced sideways), the edge arrow plate,
        // the clue marker, the examined seal and the lock on the locked Record button
        public Sprite arPlaque, arArrowPlate, arMarker, arMarkerDone, arLock;

        // Login + registration in concept A "Bookcase Alcove" (Fix_DZ): the two bookcases (not stretched), the brass field slot and the
        // label tag (9-sliced sideways), the tick box pair and the eye pair
        public Sprite laLoginCase, laRegCase, laInput, laTag, laTickOff, laTickOn, laEyeOpen, laEyeClosed;
        // the login bookcase's two cabinet doors (Fix_EI, Codex T-029): they swing open on the entrance and close on sign-in;
        // empty = no doors (the other bookcase animations still run)
        public Sprite laDoorLeft, laDoorRight;

        /// <summary>True when the login / registration bookcase art is set (Fix_DZ).</summary>
        public bool LoginBookcase => laLoginCase != null && laRegCase != null && laInput != null && laTag != null && laTickOff != null && laTickOn != null && laEyeOpen != null && laEyeClosed != null;

        /// <summary>True when the AR screens' art is set (Fix_DX).</summary>
        public bool ArHud => arPlaque != null && arArrowPlate != null && arMarker != null && arMarkerDone != null;

        // Mico's picks of 9 Oct (Fix_EA): the Book 3D view's display cabinet (9-sliced) and its brass picture niche, the pressed close coin, the Skip chevrons
        public Sprite bvCabinet, bvNiche, closeButtonPressed, csChevrons;

        /// <summary>True when the Book 3D view's display-case art is set (Fix_EA).</summary>
        public bool BookCabinet => bvCabinet != null && bvNiche != null && arPlaque != null && laTag != null && arMarkerDone != null && uiCard != null;

        // The pause menu of the earlier concept (Fix_EA, asked for by Mico's members): four round gold buttons with a dark icon and the word under each
        public Sprite hudPauseRound, hudPauseRoundPressed;

        /// <summary>True when the round pause buttons are set (Fix_EA); then they replace the tan card with rows.</summary>
        public bool PauseRound => hudPauseRound != null && hudPauseRoundPressed != null && hudIconResume != null && hudIconSave != null && hudIconOptions != null && hudIconQuit != null;

        /// <summary>True when the pause-menu rows are set (Fix_DW).</summary>
        public bool PauseRows => hudMenuRow != null && hudMenuRowHot != null && hudIconResume != null && hudIconSave != null && hudIconOptions != null && hudIconQuit != null;

        /// <summary>True when the Options brass art is set (Fix_DP).</summary>
        public bool OptionsBrass => optBoard != null && optRow != null && optTab != null && optTabSelected != null
                                    && optSliderTrack != null && optSliderKnob != null && optArrow != null && optValueBox != null;

        [Header("Achievement pop-up: concept A Cabinet Plaque (Fix_FJ; empty = the ribbon and sunburst)")]
        public Sprite acNiche;            // the display niche (1216 x 960, shelf top at y 592 from the top), drawn Simple at its own shape
        public Sprite acHeadingPlate;     // the brass heading plate (880 x 144)
        public Sprite acTitlePanel;       // the recessed dark-wood title panel (1120 x 192)
        public Sprite acCushion;          // the velvet cushion under the medal (544 x 112)
        public Sprite acToastPlate;       // the bronze/silver toast plaque (1200 x 224, sliced L248 R64 T32 B32)
        public bool CabinetPopup => acNiche != null && acHeadingPlate != null && acTitlePanel != null && acCushion != null && acToastPlate != null;

        [Header("Trophy Cabinet (Fix_DO; empty = the Fix_DJ cards)")]
        public Sprite achCabinet;         // the cabinet as the 1800 x 946 board: skyline band y 38..258, tab column x 42..308, shelf panel x 342..1762 / y 292..898
        public Sprite achNiche;           // one shelf niche (an entry), 640 x 232, shelf ledge along the bottom
        public Sprite achNicheLocked;     // the same niche, locked (same outline)
        public Sprite achTab;             // category button (248 x 66)
        public Sprite achTabSelected;     // the same button in gold: the open tab
        public Sprite achNuevoPill;       // red "Nuevo" pill (150 x 44)

        /// <summary>True when the Trophy Cabinet art is set on top of the dark art (Fix_DO).</summary>
        public bool CabinetScreen => DarkScreen && achCabinet != null && achNiche != null && achTab != null && achTabSelected != null;

        [Header("Text")]
        public TMP_FontAsset font;
        public Material inkMaterial;      // dark ink on parchment
        public Material lightMaterial;    // light text on dark or red
        public Color ink = new Color(0.17f, 0.09f, 0.03f);
        public Color inkSoft = new Color(0.33f, 0.21f, 0.10f);
        public Color gold = new Color(0.98f, 0.85f, 0.55f);
        public Color goldRule = new Color(0.72f, 0.52f, 0.18f);
        public Color parchmentText = new Color(0.98f, 0.93f, 0.80f);

        [Header("Sounds (empty slots use generated placeholders)")]
        public AudioClip unlockClip;
        public AudioClip goldUnlockClip;
        public AudioClip openClip;
        [Range(0f, 1f)] public float volume = 0.8f;

        public Sprite Medal(AchievementTier tier, bool unlocked)
        {
            // Fix_DJ: the new medals when they are set (only achievement medals come through here; the leaderboard
            // and Options use the medal fields directly and keep the old ones)
            if (!unlocked) return medalLockedDark != null ? medalLockedDark : medalLocked;
            switch (tier)
            {
                case AchievementTier.Gold: return medalGoldDark != null ? medalGoldDark : medalGold;
                case AchievementTier.Silver: return medalSilverDark != null ? medalSilverDark : medalSilver;
                default: return medalBronzeDark != null ? medalBronzeDark : medalBronze;
            }
        }

        /// <summary>Raised icon colour on each medal (a bright shade of that metal).</summary>
        public static Color ReliefColor(AchievementTier tier, bool unlocked)
        {
            if (!unlocked) return new Color(0.20f, 0.19f, 0.18f, 0.95f);
            switch (tier)
            {
                case AchievementTier.Gold: return new Color(1.00f, 0.86f, 0.52f);
                case AchievementTier.Silver: return new Color(0.95f, 0.97f, 1.00f);
                default: return new Color(1.00f, 0.78f, 0.58f);
            }
        }

        /// <summary>The shadow under a raised icon (or the light edge of an engraved one when locked).</summary>
        public static Color ReliefShadow(bool unlocked) =>
            unlocked ? new Color(0.16f, 0.09f, 0.03f, 0.85f) : new Color(0.78f, 0.75f, 0.70f, 0.22f);
    }
}
