using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.UI;
using static Lampara.Achievements.AchievementUI;
namespace Lampara.Currency
{
    /// <summary>
    /// The Jeweler's Case (demo shop). Fix_GQ: rebuilt as a jeweler's cabinet: the harbour board of the Options screen, Simoun's
    /// silhouette under a lamp in the left alcove (he talks: <see cref="JewelerSilhouette"/>), a parchment note with his words,
    /// and the four tools as display cards (each on a velvet cushion with a price tag) in two rows of two.
    /// All sizes are in board units (the board is 1800 x 946 on a 1920 x 1080 canvas), measured from the board's top-left.
    /// </summary>
    public class JewelersCaseShop : MonoBehaviour
    {
        private static JewelersCaseShop current;
        private static bool greetedThisSession;
        public static bool IsOpen=>current!=null&&current.gameObject.activeInHierarchy;
        /// <summary>True once the shop has been opened in this run of the game (the Lobby badge stops calling the player over).</summary>
        public static bool OpenedThisSession {get;private set;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void ResetStatics(){current=null;greetedThisSession=false;OpenedThisSession=false;}

        private readonly string[] ids={"insight","compass","oil","lens"};
        public static readonly string[] Names={"Simoun's Insight","Seeker's Compass","Lamp Oil Flask","Jeweler's Loupe"};
        public static readonly string[] Descriptions={"Marks one dangerous answer on a choice line.","Shows the way to the hidden artifact at once.","Refills your lantern in a dark room.","Points at a clue you have not examined yet."};
        public static readonly string[] BoughtLines=
        {
            "A wise choice. Know which word will hang you before you say it.",
            "The compass does not lie. Follow it when the room hides too much.",
            "Oil for the dark. A lamp that dies leaves you blind.",
            "Look closer. The smallest mark tells the whole story.",
        };
        public const string GreetFirst="Welcome. Every piece in this case buys you a little safety.";
        public const string GreetBack="Back again? Good. A careful man prepares.";
        public const string GreetRich="Your purse is heavy. Spend it before the night does.";
        public const string GreetPoor="Your purse is light. Right answers and found clues will fill it.";
        public const string RefusePoor="Not enough Reales for that. Earn more in the quests.";
        public const string RefuseFull="You carry enough of those. Leave some for another day.";

        private TMP_Text balance;private TMP_Text[] counts=new TMP_Text[4];private Button[] buy=new Button[4];
        private readonly GameObject[] refusers=new GameObject[4];
        private readonly RectTransform[] ownedFills=new RectTransform[4];
        private Image dim,coin;private RectTransform window;private CanvasGroup windowGroup;
        private readonly RectTransform[] cards=new RectTransform[4];
        private readonly CanvasGroup[] cardGroups=new CanvasGroup[4];
        private readonly Image[] icons=new Image[4],flashes=new Image[4],halos=new Image[4];
        private readonly bool[] iconBusy=new bool[4];
        private RectTransform alcove;private CanvasGroup alcoveGroup,noteGroup;private JewelerSilhouette jeweler;
        private int shownBalance=-1;private Coroutine counting;private bool closing;
        private float fit=1f;   // Fix_GR: the cabinet's scale on this screen (1 on 16:9 and wider, smaller on 16:10 and 4:3 tablets)

        public static void Show()
        {
            if(!Wallet.Enabled||IsOpen)return;
            OpenedThisSession=true;
            var c=CurrencyUI.Canvas("JewelersCase",865);current=c.gameObject.AddComponent<JewelersCaseShop>();current.Build();
        }
        /// <summary>Closes the shop with a short fade; it counts as closed (IsOpen false, taps pass through) from the first frame.</summary>
        public static bool CloseCurrent()
        {
            if(!IsOpen)return false;
            var shop=current;current=null;shop.closing=true;
            CurrencyFxHost.Run(shop.CloseAnim());return true;
        }
        /// <summary>For tests: the jeweler of the open shop (null when it is closed).</summary>
        public static JewelerSilhouette Jeweler=>current!=null?current.jeweler:null;
        private void OnEnable(){Wallet.Changed+=Refresh;}
        private void OnDisable(){Wallet.Changed-=Refresh;}
        private void Update()
        {
            if(!Wallet.Enabled){CloseCurrent();return;}
            // the tools on their cushions: the light behind each breathes, and each sways a little, one after the other
            float t=Time.unscaledTime;
            for(int i=0;i<4;i++)
            {
                if(halos[i]!=null){var c=halos[i].color;c.a=0.22f+0.10f*Mathf.Sin(t*1.6f+i*1.4f);halos[i].color=c;}
                if(icons[i]!=null&&!iconBusy[i])icons[i].rectTransform.localRotation=Quaternion.Euler(0f,0f,1.6f*Mathf.Sin(t*0.9f+i*1.9f));
            }
        }
        private void Build()
        {
            var art=AchievementArt.Instance;
            dim=NewImage("Dim",transform,null,new Color(0.03f,0.02f,0.01f,0.93f));Stretch(dim.rectTransform);dim.raycastTarget=true;
            bool board=art.optBoard!=null;
            window=(board?NewImage("Cabinet",transform,art.optBoard,Color.white):NewSliced("Cabinet",transform,art.optRow,Color.white,3f)).rectTransform;
            window.sizeDelta=new Vector2(1800,946);
            var canvasRect=(RectTransform)transform;Canvas.ForceUpdateCanvases();
            fit=Mathf.Min(1f,(canvasRect.rect.width-60f)/1800f,(canvasRect.rect.height-40f)/946f);
            windowGroup=CurrencyFx.Group(window.gameObject);

            // ---- the harbour band: title, purse, close ----
            var title=NewText("Title",window,"The Jeweler's Case",60,art.gold,true);TopLeft(title.rectTransform,470,24,800,104);Fit(title,44,60,false);
            var purse=NewSliced("Purse",window,art.optRow,Color.white,3.4f).rectTransform;TopLeft(purse,1300,40,330,84);
            CurrencyUI.Light(purse,"PurseGlow",-34,-28,140,new Color(1f,0.82f,0.42f,0.35f));
            coin=CurrencyUI.Icon(purse,"coin",-12,-8,100);
            balance=NewText("Balance",purse,"",40,art.gold,true);TopLeft(balance.rectTransform,96,10,220,64);balance.alignment=TextAlignmentOptions.Left;Fit(balance,28,40,false);
            CurrencyFx.Pivot(balance.rectTransform,new Vector2(0f,0.5f));
            var close=NewImage("Close",window,art.closeButton,Color.white);TopLeft(close.rectTransform,1668,30,100,100);close.raycastTarget=true;close.gameObject.AddComponent<Button>().onClick.AddListener(()=>CloseCurrent());

            BuildAlcove(art);

            // ---- the four tools, two rows of two ----
            for(int i=0;i<4;i++)
            {
                string id=ids[i];int index=i;
                float x=500+(i%2)*632,y=304+(i/2)*304;
                var card=NewSliced("Card_"+id,window,art.optRow,Color.white,3f).rectTransform;TopLeft(card,x,y,618,290);
                cards[i]=card;cardGroups[i]=CurrencyFx.Group(card.gameObject);
                // the tool on its cushion, lit from behind
                halos[i]=CurrencyUI.Light(card,"Halo",2,-26,232,new Color(1f,0.80f,0.40f,0.25f));
                if(art.acCushion!=null){var cushion=NewImage("Cushion",card,art.acCushion,Color.white);TopLeft(cushion.rectTransform,20,150,196,40);}
                icons[i]=CurrencyUI.Icon(card,id,43,14,150);
                counts[i]=NewText("Owned",card,"",27,CurrencyUI.Cream,true);TopLeft(counts[i].rectTransform,14,198,208,36);Fit(counts[i],22,27,false);
                var bar=NewImage("OwnedTrack",card,null,new Color(0f,0f,0f,0.45f));TopLeft(bar.rectTransform,34,242,168,8);
                var fill=NewImage("OwnedFill",bar.transform,null,new Color32(232,199,102,255)).rectTransform;
                fill.anchorMin=Vector2.zero;fill.anchorMax=new Vector2(0f,1f);fill.offsetMin=fill.offsetMax=Vector2.zero;ownedFills[i]=fill;
                var name=NewText("Name",card,Names[i],38,art.gold,true);TopLeft(name.rectTransform,236,18,366,50);name.alignment=TextAlignmentOptions.Left;Fit(name,28,38,false);
                var rule=NewImage("Rule",card,null,new Color(0.91f,0.78f,0.40f,0.35f));TopLeft(rule.rectTransform,236,72,366,2);
                var desc=NewText("Description",card,Descriptions[i],28,CurrencyUI.Cream,true);TopLeft(desc.rectTransform,236,82,366,100);desc.alignment=TextAlignmentOptions.TopLeft;Fit(desc,24,28,true);
                // price tag + Buy
                bool brass=art.laTag!=null;
                var tag=brass?NewImage("PriceTag",card,art.laTag,Color.white):NewSliced("PriceTag",card,art.optRow,Color.white,4f);TopLeft(tag.rectTransform,236,204,160,62);
                CurrencyUI.Icon(tag.transform,"coin",18,9,44);
                var price=NewText("Price",tag.transform,(Wallet.Rule(id)?.price??0).ToString(),34,brass?ButtonPlate.PrimaryText:art.gold,!brass);TopLeft(price.rectTransform,64,7,80,48);Fit(price,26,34,false);
                buy[i]=CurrencyUI.Plate(card,"Buy_"+id,"Buy",408,194,194,80,()=>{if(Wallet.Buy(id)){CurrencyUI.Sound("Sfx_CoinSpend");BuyFx(index);}});
                // while Buy is off, a tap on it still gets an answer from the jeweler
                var refuse=NewImage("Refuse_"+id,card,null,new Color(0,0,0,0));TopLeft(refuse.rectTransform,408,194,194,80);refuse.raycastTarget=true;
                refuse.gameObject.AddComponent<Button>().onClick.AddListener(()=>Refuse(index));refusers[i]=refuse.gameObject;
                // a gold wash over the card that flashes when something is bought (never takes a tap)
                var flash=NewImage("Flash",card,null,new Color(1f,0.84f,0.4f,0f));Stretch(flash.rectTransform,new Vector4(6,6,6,6));flashes[i]=flash;
            }
            shownBalance=-1;Refresh();
            StartCoroutine(OpenAnim());
        }
        /// <summary>The left alcove: lamp light, Simoun's silhouette, his name tag, and the note his words are written on.</summary>
        private void BuildAlcove(AchievementArt art)
        {
            alcove=NewRect("Alcove",window);TopLeft(alcove,28,160,427,755);alcoveGroup=CurrencyFx.Group(alcove.gameObject);
            var mask=alcove.gameObject.AddComponent<RectMask2D>();mask.padding=new Vector4(8,8,8,0);
            var lamp=CurrencyUI.Light(alcove,"LampLight",-70,-60,560,new Color(1f,0.72f,0.34f,0.5f));
            var sprite=Resources.Load<Sprite>("UI/Silhouettes/Silhouette_Simoun");
            RectTransform figure=null;Image glint=null;
            if(sprite!=null)
            {
                var img=NewImage("Simoun",alcove,sprite,Color.white);img.preserveAspect=true;figure=img.rectTransform;
                float h=690f,w=h*sprite.rect.width/sprite.rect.height;
                figure.anchorMin=figure.anchorMax=new Vector2(0.5f,0f);figure.pivot=new Vector2(0.5f,0f);figure.sizeDelta=new Vector2(w,h);figure.anchoredPosition=new Vector2(6f,-18f);
                img.raycastTarget=true;img.gameObject.AddComponent<Button>().onClick.AddListener(()=>{if(jeweler!=null)jeweler.NextTip();});
            }
            bool brass=art.laTag!=null;
            var tagPlate=brass?NewImage("NameTag",window,art.laTag,Color.white):NewSliced("NameTag",window,art.optRow,Color.white,4f);
            TopLeft(tagPlate.rectTransform,46,836,390,64);
            var who=NewText("Name",tagPlate.transform,"Simoun · The Jeweler",30,brass?ButtonPlate.PrimaryText:art.gold,!brass);Stretch(who.rectTransform,new Vector4(40,4,40,6));Fit(who,20,28,false);

            // his words: a parchment note across the top of the right panel, with a pointer toward him
            bool parchment=art.uiCard!=null;
            var note=NewSliced("Note",window,parchment?art.uiCard:art.optRow,Color.white,parchment?2.6f:3f);TopLeft(note.rectTransform,500,172,1250,118);
            noteGroup=CurrencyFx.Group(note.gameObject);
            if(art.diamond!=null)
            {
                var tail=NewImage("Tail",note.transform,art.diamond,parchment?new Color32(222,186,128,255):(Color32)Color.white);
                tail.rectTransform.anchorMin=tail.rectTransform.anchorMax=new Vector2(0f,0.5f);tail.rectTransform.sizeDelta=new Vector2(34,34);tail.rectTransform.anchoredPosition=new Vector2(-8f,0f);
            }
            var words=NewText("Words",note.transform,"",33,parchment?art.ink:(Color)CurrencyUI.Cream,!parchment);Stretch(words.rectTransform,new Vector4(48,14,48,16));Fit(words,25,33,true);
            words.gameObject.AddComponent<LocSkip>();   // the jeweler translates his own lines (they are typed letter by letter)
            note.raycastTarget=true;note.gameObject.AddComponent<Button>().onClick.AddListener(()=>{if(jeweler!=null)jeweler.NextTip();});

            jeweler=alcove.gameObject.AddComponent<JewelerSilhouette>();
            jeweler.figure=figure;jeweler.lampGlow=lamp;jeweler.glint=glint;jeweler.note=note.rectTransform;jeweler.words=words;
        }
        private string Greeting()
        {
            bool canAfford=false;
            for(int i=0;i<4;i++)if(Wallet.CanBuy(ids[i]))canAfford=true;
            string line=!canAfford&&Wallet.Balance<15?GreetPoor:!greetedThisSession?GreetFirst:Wallet.Balance>=500?GreetRich:GreetBack;
            greetedThisSession=true;return line;
        }
        private void Refuse(int i)
        {
            if(closing||jeweler==null)return;
            var rule=Wallet.Rule(ids[i]);
            bool full=rule!=null&&Wallet.Count(ids[i])>=rule.max;
            jeweler.Say(full?RefuseFull:RefusePoor);
            Lampara.FX.JuiceAudio.Play(Lampara.FX.JuiceSfx.Thud(),0.25f);
            if(cards[i]!=null)StartCoroutine(Shake(cards[i]));
        }
        private IEnumerator Shake(RectTransform rt)
        {
            Vector2 home=rt.anchoredPosition;
            for(float e=0f;e<0.3f;e+=CurrencyFx.Dt)
            {
                if(rt==null)yield break;
                rt.anchoredPosition=home+new Vector2(9f*Mathf.Sin(e*62f)*(1f-e/0.3f),0f);
                yield return null;
            }
            if(rt!=null)rt.anchoredPosition=home;
        }
        private IEnumerator OpenAnim()
        {
            const float total=0.95f;
            float dimAlpha=dim.color.a;
            var home=new Vector2[4];
            for(int i=0;i<4;i++){home[i]=cards[i].anchoredPosition;cardGroups[i].alpha=0f;}
            Vector2 alcoveHome=alcove.anchoredPosition;alcoveGroup.alpha=0f;
            if(noteGroup!=null)noteGroup.alpha=0f;
            windowGroup.alpha=0f;bool spoke=false;
            for(float e=0f;e<total&&!closing;e+=CurrencyFx.Dt)
            {
                if(window==null)yield break;
                var c=dim.color;c.a=dimAlpha*Mathf.Clamp01(e/0.2f);dim.color=c;
                windowGroup.alpha=CurrencyFx.OutCubic(e/0.26f);
                window.localScale=Vector3.one*fit*Mathf.LerpUnclamped(0.93f,1f,CurrencyFx.OutBack(e/0.34f,1.1f));
                // the jeweler steps out of the dark
                float a=CurrencyFx.OutCubic((e-0.16f)/0.42f);
                alcoveGroup.alpha=a;alcove.anchoredPosition=alcoveHome+new Vector2(-40f*(1f-a),0f);
                for(int i=0;i<4;i++)
                {
                    float k=CurrencyFx.OutCubic((e-0.24f-i*0.08f)/0.32f);
                    cardGroups[i].alpha=k;
                    cards[i].anchoredPosition=home[i]+new Vector2(0f,-30f*(1f-k));
                }
                if(!spoke&&e>=0.52f){spoke=true;if(noteGroup!=null)noteGroup.alpha=1f;if(jeweler!=null)jeweler.Say(Greeting());}
                yield return null;
            }
            if(window==null||closing)yield break;
            var f=dim.color;f.a=dimAlpha;dim.color=f;windowGroup.alpha=1f;window.localScale=Vector3.one*fit;
            alcoveGroup.alpha=1f;alcove.anchoredPosition=alcoveHome;if(noteGroup!=null)noteGroup.alpha=1f;
            for(int i=0;i<4;i++){cardGroups[i].alpha=1f;cards[i].anchoredPosition=home[i];}
            if(!spoke&&jeweler!=null)jeweler.Say(Greeting());
        }
        private IEnumerator CloseAnim()
        {
            if(dim!=null)dim.raycastTarget=false;
            if(windowGroup!=null)windowGroup.blocksRaycasts=false;
            float dimAlpha=dim!=null?dim.color.a:0f;
            for(float e=0f;e<0.18f;e+=CurrencyFx.Dt)
            {
                if(window==null)yield break;
                float k=e/0.18f;
                var c=dim.color;c.a=dimAlpha*(1f-k);dim.color=c;
                windowGroup.alpha=1f-CurrencyFx.OutCubic(k);
                window.localScale=Vector3.one*fit*Mathf.Lerp(1f,0.95f,k);
                yield return null;
            }
            if(this!=null)Destroy(gameObject);
        }
        private IEnumerator IconPunch(int i)
        {
            iconBusy[i]=true;icons[i].rectTransform.localRotation=Quaternion.identity;
            yield return CurrencyFx.Punch(icons[i].transform,1.25f,0.32f);
            iconBusy[i]=false;
        }
        private void BuyFx(int i)
        {
            if(closing)return;
            var flash=flashes[i];
            if(flash!=null){var c=flash.color;c.a=0.4f;flash.color=c;StartCoroutine(CurrencyFx.FadeAlpha(flash,0.4f,0f,0.5f));}
            if(icons[i]!=null)StartCoroutine(IconPunch(i));
            if(counts[i]!=null)StartCoroutine(CurrencyFx.Punch(counts[i].transform,1.2f,0.28f));
            if(balance!=null){StartCoroutine(CurrencyFx.Punch(balance.transform,1.1f,0.3f));StartCoroutine(CurrencyFx.ColorBack(balance,Color.white,AchievementArt.Instance.gold,0.5f));}
            if(coin!=null)StartCoroutine(CurrencyFx.Spin(coin.transform,0.45f));
            if(jeweler!=null)jeweler.Say(BoughtLines[i]);
        }
        private static string BalanceText(int n)=>n.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
        private void SetBalance(int target)
        {
            if(counting!=null){StopCoroutine(counting);counting=null;}
            if(shownBalance<0||target==shownBalance||!isActiveAndEnabled||closing){shownBalance=target;balance.text=BalanceText(target);return;}
            counting=StartCoroutine(CurrencyFx.Count(balance,shownBalance,target,0.4f,BalanceText,v=>shownBalance=v));
        }
        private void Refresh()
        {
            if(balance!=null)SetBalance(Wallet.Balance);
            for(int i=0;i<4;i++)
            {
                var rule=Wallet.Rule(ids[i]);int have=Wallet.Count(ids[i]),max=rule!=null?Mathf.Max(1,rule.max):1;
                if(counts[i]!=null)counts[i].text="Owned: "+have;
                if(ownedFills[i]!=null)ownedFills[i].anchorMax=new Vector2(Mathf.Clamp01(have/(float)max),1f);
                bool can=Wallet.CanBuy(ids[i]);
                if(buy[i]!=null)buy[i].interactable=can;
                if(refusers[i]!=null)refusers[i].SetActive(!can);
            }
        }
    }
}
