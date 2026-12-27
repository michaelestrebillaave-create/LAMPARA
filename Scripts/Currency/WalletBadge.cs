using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.UI;
using static Lampara.Achievements.AchievementUI;
namespace Lampara.Currency
{
    /// <summary>
    /// The purse in the Lobby (demo). Fix_GQ: a dark-wood plaque with the coin standing out of its left end in a warm light,
    /// the balance in gold, and a small gold "+" that says "tap to open the shop". Once per run of the game, if the shop has
    /// not been opened yet, Simoun's silhouette calls the player over in a small note under the purse.
    /// </summary>
    public class WalletBadge : MonoBehaviour
    {
        private static WalletBadge instance;
        private static bool calledThisSession;
        // Fix_GR: where the purse sits. Wide screens (16:9 and wider): top right, left of the mail. Narrower screens (16:10, 4:3
        // tablets) lose width but not height: the top right is then full (logo, mail, the leaderboard's seal and handle), so the
        // purse sits in the empty strip above the LAMPARA letters, just left of the mail (Mico's pick), and Simoun's note opens
        // beside it to the left instead of under it (under it would cover the letters). While the server banner is up it covers that strip, so
        // the purse waits in the empty bottom-right corner beside Exit; a wide-screen purse steps down below the banner.
        private static readonly Vector2 WideHome=new Vector2(-405,-147);
        private static readonly Vector2 NarrowHome=new Vector2(-410,-86);    // centre 86 down (the strip between the frame and the letters), 12 units left of the mail's ring
        private static readonly Vector2 CornerHome=new Vector2(-195,-736);   // narrow screen + banner: beside Exit, bottom right
        private bool narrow;
        private const float WideNoteWidth=430f,NarrowNoteWidth=280f;
        public const float NarrowBelowWidth=1800f;   // canvas width in units (1080 high): 16:9 = 1920, 16:10 = 1728, 4:3 = 1440
        private Vector2 Home=WideHome;private Vector2 slot=WideHome;private bool entering;
        public static Vector2 CurrentSlot=>instance!=null?instance.slot:WideHome;
        public static bool CurrentlyShown=>instance!=null&&instance.group!=null&&instance.group.alpha>0.5f;
        public const string CallLine="The case is open. Come and look.";
        private GameObject badge;private CanvasGroup group;private TMP_Text balance;
        private RectTransform rect;private Image coin,coinGlow;private int shownBalance=-1;private Coroutine counting;
        private RectTransform canvasRect;private float nextCoverLook;private bool covered;
        private RectTransform tail;
        private RectTransform call;private CanvasGroup callGroup;private float visibleFor;private bool calling;
        private Lampara.Lobby.LeaderboardScroll board;private float nextBoardLook;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void ResetStatics(){instance=null;calledThisSession=false;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]private static void Install()
        {
            if(!OfflineMode.Reales||instance!=null)return;
            var go=new GameObject("WalletDriver");DontDestroyOnLoad(go);instance=go.AddComponent<WalletBadge>();
            instance.Loaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }
        private void OnEnable(){SceneManager.sceneLoaded+=Loaded;Wallet.Changed+=Refresh;}
        private void OnDisable(){SceneManager.sceneLoaded-=Loaded;Wallet.Changed-=Refresh;}
        private void Loaded(Scene scene,LoadSceneMode mode)
        {
            board=null;calling=false;visibleFor=0f;
            if(scene.name=="LobbyScene")StartCoroutine(Build());
        }
        private IEnumerator Build()
        {
            while(AchievementArt.Instance==null)yield return null;
            yield return null;
            if(!Wallet.Enabled)yield break;
            Wallet.BeginVisit();
            var art=AchievementArt.Instance;
            var c=CurrencyUI.Canvas("DemoWallet",515);badge=c.gameObject;   // Fix_GR: under every Lobby panel and card (Achievements 520, the rest 860+)
            canvasRect=(RectTransform)c.transform;Home=PickHome();slot=Home;
            var holder=NewRect("WalletBadge",c.transform);holder.anchorMin=holder.anchorMax=new Vector2(1,1);holder.anchoredPosition=Home;holder.sizeDelta=new Vector2(280,92);rect=holder;
            group=holder.gameObject.AddComponent<CanvasGroup>();
            var plate=NewSliced("Plate",holder,art.optRow,Color.white,3.4f);Stretch(plate.rectTransform,new Vector4(26,4,0,4));
            var wood=NewImage("Wood",plate.transform,null,new Color32(42,27,18,245));Stretch(wood.rectTransform,new Vector4(12,12,12,12));wood.transform.SetAsFirstSibling();
            plate.raycastTarget=true;plate.gameObject.AddComponent<Button>().onClick.AddListener(JewelersCaseShop.Show);
            HitAreaMin.On(plate,0,100,5);
            coinGlow=CurrencyUI.Light(holder,"CoinGlow",-34,-28,150,new Color(1f,0.80f,0.40f,0.4f));
            coin=CurrencyUI.Icon(holder,"coin",-10,-8,108);
            balance=NewText("Balance",holder,"",40,art.gold,true);TopLeft(balance.rectTransform,100,14,112,64);Fit(balance,26,40,false);
            // the small gold "+": the purse opens the shop
            var plus=NewImage("Plus",holder,art.hudPauseRound!=null?art.hudPauseRound:art.closeButton,Color.white);TopLeft(plus.rectTransform,214,22,54,48);plus.preserveAspect=true;
            if(art.hudPauseRound!=null){var cross=NewText("Cross",plus.transform,"+",38,ButtonPlate.PrimaryText,false);Stretch(cross.rectTransform,new Vector4(0,0,0,6));cross.gameObject.AddComponent<LocSkip>();}
            BuildCall(c.transform,art);
            shownBalance=-1;Refresh();
            StartCoroutine(Entrance());
        }
        /// <summary>The note under the purse in which Simoun calls the player over (hidden until it is time).</summary>
        private void BuildCall(Transform canvas,AchievementArt art)
        {
            bool parchment=art.uiCard!=null;
            var note=NewSliced("WalletCall",canvas,parchment?art.uiCard:art.optRow,Color.white,parchment?3f:3.4f);call=note.rectTransform;
            call.anchorMin=call.anchorMax=new Vector2(1,1);call.pivot=new Vector2(0.5f,1f);call.sizeDelta=new Vector2(430,96);call.anchoredPosition=NoteSpot(slot);
            callGroup=CurrencyFx.Group(note.gameObject);callGroup.alpha=0f;callGroup.blocksRaycasts=false;
            note.raycastTarget=true;note.gameObject.AddComponent<Button>().onClick.AddListener(JewelersCaseShop.Show);
            if(art.diamond!=null)
            {
                var tailImage=NewImage("Tail",call,art.diamond,parchment?new Color32(222,186,128,255):(Color32)Color.white);
                tail=tailImage.rectTransform;tail.anchorMin=tail.anchorMax=new Vector2(0.5f,1f);tail.sizeDelta=new Vector2(30,30);tail.anchoredPosition=new Vector2(0f,4f);
            }
            // his head and shoulders in a small window (the full silhouette behind a mask)
            var sprite=Resources.Load<Sprite>("UI/Silhouettes/Silhouette_Simoun");
            float textLeft=30f;
            if(sprite!=null)
            {
                var window=NewRect("Head",call);TopLeft(window,16,10,76,76);window.gameObject.AddComponent<RectMask2D>();
                var back=NewImage("Back",window,CurrencyUI.Glow(),new Color(1f,0.78f,0.4f,0.55f));Stretch(back.rectTransform,new Vector4(-10,-10,-10,-10));
                var img=NewImage("Simoun",window,sprite,Color.white);float h=250f,w=h*sprite.rect.width/sprite.rect.height;
                img.rectTransform.anchorMin=img.rectTransform.anchorMax=new Vector2(0.5f,1f);img.rectTransform.pivot=new Vector2(0.5f,1f);img.rectTransform.sizeDelta=new Vector2(w,h);img.rectTransform.anchoredPosition=new Vector2(-4f,-2f);
                textLeft=100f;
            }
            var words=NewText("Words",call,Lampara.Settings.Loc.T(CallLine),27,parchment?art.ink:(Color)CurrencyUI.Cream,!parchment);Stretch(words.rectTransform,new Vector4(textLeft,12,24,14));Fit(words,19,27,true);
            words.gameObject.AddComponent<LocSkip>();
        }
        private IEnumerator Call()
        {
            calling=true;calledThisSession=true;
            Vector2 home=NoteSpot(slot);call.anchoredPosition=home;
            for(float e=0f;e<0.3f;e+=CurrencyFx.Dt)
            {
                if(call==null)yield break;
                float k=CurrencyFx.OutCubic(e/0.3f);callGroup.alpha=k;call.anchoredPosition=home+new Vector2(0f,14f*(1f-k));
                call.localScale=Vector3.one*Mathf.LerpUnclamped(0.9f,1f,CurrencyFx.OutBack(e/0.3f,1.2f));
                yield return null;
            }
            if(call==null)yield break;
            callGroup.alpha=1f;call.anchoredPosition=home;call.localScale=Vector3.one;callGroup.blocksRaycasts=true;
            if(coin!=null)StartCoroutine(CurrencyFx.Spin(coin.transform,0.5f));
            for(float held=0f;held<6.5f&&!JewelersCaseShop.OpenedThisSession;held+=Time.unscaledDeltaTime)yield return null;
            if(call==null)yield break;
            callGroup.blocksRaycasts=false;
            for(float e=0f;e<0.35f;e+=CurrencyFx.Dt)
            {
                if(call==null)yield break;
                callGroup.alpha=1f-CurrencyFx.OutCubic(e/0.35f);
                yield return null;
            }
            if(call!=null)callGroup.alpha=0f;
            calling=false;
        }
        /// <summary>The badge slides in from the right and its coin turns once.</summary>
        private IEnumerator Entrance()
        {
            var r=rect;entering=true;
            for(float e=0f;e<0.45f;e+=CurrencyFx.Dt)
            {
                if(r==null)yield break;
                r.anchoredPosition=slot+new Vector2(70f*(1f-CurrencyFx.OutCubic(e/0.45f)),0f);
                yield return null;
            }
            entering=false;
            if(r!=null)r.anchoredPosition=slot;
            if(coin!=null)StartCoroutine(CurrencyFx.Spin(coin.transform,0.5f));
        }
        private void Refresh()
        {
            if(balance==null)return;
            int target=Wallet.Balance;
            if(counting!=null){StopCoroutine(counting);counting=null;}
            if(shownBalance<0||target==shownBalance||!isActiveAndEnabled){shownBalance=target;balance.text=target.ToString();return;}
            counting=StartCoroutine(CurrencyFx.Count(balance,shownBalance,target,0.45f,n=>n.ToString(),v=>shownBalance=v));
            if(rect!=null)StartCoroutine(CurrencyFx.Punch(rect,target>shownBalance?1.14f:1.06f,0.32f));
            if(coin!=null&&target>shownBalance)StartCoroutine(CurrencyFx.Spin(coin.transform,0.45f));
        }
        private Vector2 PickHome()
        {
            float w=canvasRect!=null?canvasRect.rect.width:1920f;
            narrow=w<NarrowBelowWidth;
            if(!narrow)return WideHome;
            return Lampara.Lobby.LobbyAnnouncement.Showing?CornerHome:NarrowHome;
        }
        /// <summary>Where Simoun's note goes for the purse at <paramref name="at"/> (its top-centre point).</summary>
        private Vector2 NoteSpot(Vector2 at)
        {
            if(narrow&&at.y>-300f)return at+new Vector2(-(140f+24f+NarrowNoteWidth*0.5f),48f);   // beside the purse, to the left (the mail is on its right)
            return at+new Vector2(0f,-64f);    // under the purse (Mico: keep it as it was on wide screens; it fades after a few seconds)
        }
        /// <summary>Fix_GR: true while anything else is on the Lobby screen: a panel (Quest Map, Achievements, Options, the Book and its
        /// 3D view, the replay picker, the leaderboard), the shop, a guide, a letter or What's New card, any notice card (Leave the Game?,
        /// Reset Demo, privacy...), or a scene load. The object searches run five times a second, not every frame.</summary>
        private bool Covered()
        {
            if(JewelersCaseShop.IsOpen||Lampara.Lobby.LobbyMenuAnimator.Covered||Lampara.Glossary.GlossaryService.IsOpen||Lampara.Glossary.GlossaryModelViewer.IsOpen
               ||AchievementsPanel.IsOpen||Lampara.Settings.SettingsPanel.IsOpen||(Lampara.Lobby.LobbyGuide.IsOpen&&!Lampara.Lobby.LobbyGuide.IsTour)||Lampara.Lobby.LobbyMail.IsOpen
               ||Lampara.Settings.PrivacyNotice.IsOpen||Lampara.Quests.QuestReplayPicker.IsOpen||TutorialCoach.IsShowing
               ||ARNoticeCard.OpenCount>0||Lampara.Lobby.PatchNotesCard.OpenCount>0)return true;
            if(Time.unscaledTime>=nextCoverLook)
            {
                nextCoverLook=Time.unscaledTime+0.2f;
                if(board==null&&Time.unscaledTime>=nextBoardLook){board=FindAnyObjectByType<Lampara.Lobby.LeaderboardScroll>();nextBoardLook=Time.unscaledTime+1f;}
                var loader=FindAnyObjectByType<LevelLoader>();
                covered=loader!=null&&loader.IsLoading;
            }
            if(board!=null&&(board.IsOpen||board.OpenAmount>0.05f))return true;
            return covered;
        }
        private void Update()
        {
            if(badge==null||group==null)return;
            bool show=Wallet.Enabled && SceneManager.GetActiveScene().name=="LobbyScene" && !Covered();
            // Fix_GR: hiding is quick (gone in 0.1 s, so it never shows over a panel that is opening); coming back is softer
            group.alpha=Mathf.MoveTowards(group.alpha,show?1:0,Time.unscaledDeltaTime*(show?5f:10f));
            // the spot: re-checked every frame (a phone can turn, the editor window can change), the banner pushes it down
            Home=PickHome();
            Vector2 want=Home;
            if(!narrow&&Lampara.Lobby.LobbyAnnouncement.Showing&&Home.y>-(Lampara.Lobby.LobbyAnnouncement.BottomFromTop+60f))want=new Vector2(Home.x,-(Lampara.Lobby.LobbyAnnouncement.BottomFromTop+16f+46f));
            slot=Vector2.Lerp(slot,want,1f-Mathf.Exp(-12f*CurrencyFx.Dt));
            if(rect!=null&&!entering)rect.anchoredPosition=slot;
            if(call!=null)
            {
                float nw=narrow?NarrowNoteWidth:WideNoteWidth;
                if(!Mathf.Approximately(call.sizeDelta.x,nw))call.sizeDelta=new Vector2(nw,call.sizeDelta.y);
                bool side=narrow&&slot.y>-300f;   // the note's pointer faces the purse: up when under it, right when beside it
                if(tail!=null){tail.anchorMin=tail.anchorMax=side?new Vector2(1f,0.5f):new Vector2(0.5f,1f);tail.anchoredPosition=side?new Vector2(4f,0f):new Vector2(0f,4f);}
                if(!calling||callGroup.alpha>=0.999f)call.anchoredPosition=NoteSpot(slot);
            }
            group.blocksRaycasts=group.interactable=show&&group.alpha>0.95f;
            if(!show&&group.alpha<0.01f&&call!=null&&callGroup.alpha>0f&&!calling)callGroup.alpha=0f;
            // the light behind the coin breathes
            if(coinGlow!=null){var c=coinGlow.color;c.a=0.32f+0.12f*Mathf.Sin(Time.unscaledTime*1.8f);coinGlow.color=c;}
            // Simoun's call: once per run, after the purse has been in view for a few seconds, never over another screen
            if(call!=null)
            {
                if(!show){if(callGroup.alpha>0f&&!calling)callGroup.alpha=0f;if(calling)call.gameObject.SetActive(false);visibleFor=0f;}
                else
                {
                    if(!call.gameObject.activeSelf){call.gameObject.SetActive(true);calling=false;callGroup.alpha=0f;callGroup.blocksRaycasts=false;}
                    visibleFor+=Time.unscaledDeltaTime;
                    if(!calledThisSession&&!calling&&!JewelersCaseShop.OpenedThisSession&&!Lampara.Lobby.LobbyGuide.IsOpen&&visibleFor>=3f)StartCoroutine(Call());
                }
            }
        }
    }
}
