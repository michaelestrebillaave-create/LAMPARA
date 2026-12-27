using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using static Lampara.Achievements.AchievementUI;
namespace Lampara.Currency
{
    public class HintButton : MonoBehaviour
    {
        private static HintButton instance;private GameObject hud;private GameObject[] buttons=new GameObject[4];private TMP_Text[] counts=new TMP_Text[4];
        private readonly string[] ids={"insight","compass","oil","lens"};
        // Fix_GO: the checks used to search the scene several times per frame. Now: the scene objects are looked up twice a second,
        // the on/off state is worked out about seven times a second, and only the sliding between rows runs every frame.
        private readonly bool[] wanted=new bool[4];private readonly bool[] wasOn=new bool[4];private readonly Vector2[] target=new Vector2[4];
        private MainQuestDialogueManager dialogue;private ArtifactInspectionController inspection;private Lampara.Quests.ARSearchGuide guide;private ARNoticeCard card;
        private float nextLook,nextCheck;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void ResetStatics(){instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]private static void Install()
        {
            if(!OfflineMode.Reales||instance!=null)return;
            var go=new GameObject("DemoHintsDriver");DontDestroyOnLoad(go);instance=go.AddComponent<HintButton>();
            instance.Loaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }
        private void OnEnable()=>SceneManager.sceneLoaded+=Loaded;
        private void OnDisable()=>SceneManager.sceneLoaded-=Loaded;
        private void Loaded(Scene scene,LoadSceneMode mode){dialogue=null;inspection=null;guide=null;card=null;nextLook=0f;nextCheck=0f;StartCoroutine(Build());}
        private IEnumerator Build()
        {
            yield return null;
            if(!Wallet.Enabled || AchievementArt.Instance==null)yield break;
            var c=CurrencyUI.Canvas("DemoHints",820);hud=c.gameObject;
            for(int i=0;i<4;i++)
            {
                string id=ids[i];var art=AchievementArt.Instance;
                var plate=NewImage("Hint_"+id,c.transform,art.closeButton,Color.white);var rt=plate.rectTransform;
                rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.anchoredPosition=new Vector2(171,-365);rt.sizeDelta=new Vector2(112,112);
                buttons[i]=plate.gameObject;plate.raycastTarget=true;plate.gameObject.AddComponent<Button>().onClick.AddListener(()=>Use(id));
                CurrencyUI.Icon(rt,id,14,14,84);
                var tag=NewSliced("CountPlate",rt,art.optRow,Color.white,3f);TopLeft(tag.rectTransform,62,74,58,44);tag.raycastTarget=false;
                counts[i]=NewText("Count",tag.transform,"",32,CurrencyUI.Cream,true);Stretch(counts[i].rectTransform);Fit(counts[i],22,32,false);counts[i].raycastTarget=false;
                buttons[i].SetActive(false);wasOn[i]=false;
            }
        }
        private void LookUp()
        {
            if(Time.unscaledTime<nextLook)return;
            nextLook=Time.unscaledTime+0.5f;
            dialogue=FindAnyObjectByType<MainQuestDialogueManager>();inspection=FindAnyObjectByType<ArtifactInspectionController>();
            guide=FindAnyObjectByType<Lampara.Quests.ARSearchGuide>();card=FindAnyObjectByType<ARNoticeCard>();
        }
        private bool Blocked()
        {
            return !Wallet.Enabled||PauseService.IsPaused||TutorialCoach.IsShowing||Lampara.Quests.LineBeats.HudHidden||card!=null
                ||Lampara.Glossary.GlossaryService.IsOpen||Lampara.Settings.SettingsPanel.IsOpen||Lampara.Quests.MainQuestCutscene.IsPlaying||Lampara.UI.ScreenFade.IsBusy;
        }
        private bool Can(string id)
        {
            if(Blocked())return false;
            if(id=="insight")return dialogue!=null&&dialogue.DemoCanInsight;
            if(id=="lens")return inspection!=null&&inspection.DemoCanLens;
            return guide!=null&&(id=="oil"?guide.DemoCanOil:guide.DemoCanCompass);
        }
        private void Update()
        {
            if(hud==null)return;
            LookUp();
            if(Time.unscaledTime>=nextCheck)
            {
                nextCheck=Time.unscaledTime+0.14f;
                int row=0;
                for(int i=0;i<4;i++)
                {
                    wanted[i]=Wallet.Count(ids[i])>0&&Can(ids[i]);
                    if(wanted[i]){target[i]=new Vector2(171,-365-row++*136);counts[i].text=Wallet.Count(ids[i]).ToString();}
                }
            }
            for(int i=0;i<4;i++)
            {
                if(buttons[i]==null)continue;
                var rt=(RectTransform)buttons[i].transform;
                if(wanted[i]&&!wasOn[i])
                {
                    // a hint that has just become usable pops in at its place
                    buttons[i].SetActive(true);rt.anchoredPosition=target[i];rt.localScale=Vector3.one*0.4f;
                    StartCoroutine(CurrencyFx.PopIn(rt,0.4f,0.32f));
                }
                else if(!wanted[i]&&wasOn[i])buttons[i].SetActive(false);
                else if(wanted[i])rt.anchoredPosition=Vector2.Lerp(rt.anchoredPosition,target[i],1f-Mathf.Exp(-14f*CurrencyFx.Dt));
                wasOn[i]=wanted[i];
            }
        }
        public bool Use(string id)
        {
            LookUp();
            if(Wallet.Count(id)<=0||!Can(id))return false;
            bool used=id=="insight"?dialogue.DemoUseInsight():id=="lens"?inspection.DemoUseLens():
                id=="oil"?guide.DemoUseOil():guide.DemoUseCompass();
            if(used&&Wallet.Use(id))
            {
                CurrencyUI.Sound("Sfx_HintUse");
                int i=System.Array.IndexOf(ids,id);
                if(i>=0&&buttons[i]!=null)
                {
                    var rt=(RectTransform)buttons[i].transform;
                    StartCoroutine(CurrencyFx.Ring(rt,AchievementArt.Instance.closeButton,0.45f));
                    StartCoroutine(CurrencyFx.Punch(counts[i].transform,1.4f,0.3f));
                }
                nextCheck=0f;return true;
            }
            return false;
        }
    }
}
