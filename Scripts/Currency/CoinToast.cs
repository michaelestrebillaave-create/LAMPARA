using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using static Lampara.Achievements.AchievementUI;
namespace Lampara.Currency
{
    public class CoinToast : MonoBehaviour
    {
        private static CoinToast instance;private readonly Queue<int> queue=new Queue<int>();private bool showing;private GameObject activeToast;
        // Fix_GO: "covered" used to search the scene on every frame; now it is looked at five times a second
        private SubQuestSequenceManager sequence;private bool covered;private float nextCoverLook;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void ResetStatics(){instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]private static void Install()
        {
            if(!OfflineMode.Reales||instance!=null)return;
            var go=new GameObject("CoinToastDriver");DontDestroyOnLoad(go);instance=go.AddComponent<CoinToast>();
        }
        private void OnEnable(){Wallet.Earned+=Earned;SceneManager.sceneLoaded+=Loaded;}
        private void Loaded(Scene scene,LoadSceneMode mode){sequence=null;nextCoverLook=0f;if(scene.name=="Auth Page")ClearPending();}
        public void ClearPending(){queue.Clear();StopAllCoroutines();if(activeToast!=null)Destroy(activeToast);activeToast=null;showing=false;}
        private bool Covered
        {
            get
            {
                if(Time.unscaledTime>=nextCoverLook)
                {
                    nextCoverLook=Time.unscaledTime+0.2f;
                    if(sequence==null)sequence=FindAnyObjectByType<SubQuestSequenceManager>();
                    covered=JewelersCaseShop.IsOpen||(sequence!=null&&sequence.completionPanel!=null&&sequence.completionPanel.activeInHierarchy);
                }
                return covered;
            }
        }
        private void Update(){if(!Wallet.Enabled&&(showing||queue.Count>0))ClearPending();else if(activeToast!=null)activeToast.SetActive(!Covered);}
        private void OnDisable(){Wallet.Earned-=Earned;SceneManager.sceneLoaded-=Loaded;}
        private void Earned(int n){queue.Enqueue(n);if(!showing)StartCoroutine(Show());}
        private static string RewardText(int n)=>"+"+n+" Reales";
        private IEnumerator Show()
        {
            showing=true;
            while(queue.Count>0)
            {
                while(Covered)yield return null;
                int amount=queue.Dequeue();while(queue.Count>0)amount+=queue.Dequeue();   // rewards that came while one toast was up share the next one
                if(!Wallet.Enabled)continue;
                var canvas=CurrencyUI.Canvas("CoinToast",875);DontDestroyOnLoad(canvas.gameObject);activeToast=canvas.gameObject;
                var art=AchievementArt.Instance;bool cab=art.acToastPlate!=null;   // Fix_GQ: the cabinet toast plaque (its coin well on the left), like the achievement toast
                var plate=cab?NewSliced("Toast",canvas.transform,art.acToastPlate,Color.white,224f/100f):NewSliced("Toast",canvas.transform,art.optRow,Color.white,3f);
                plate.rectTransform.anchorMin=plate.rectTransform.anchorMax=new Vector2(1f,1f);plate.rectTransform.sizeDelta=new Vector2(cab?440:430,cab?100:95);
                Vector2 home=new Vector2(-285,-310);   // Fix_GO: top right, under the Suspicion label (the middle of the screen is the speaker's face)
                plate.rectTransform.anchoredPosition=home;
                plate.raycastTarget=false;CurrencyUI.Light(plate.transform,"CoinGlow",-10,-22,144,new Color(1f,0.80f,0.40f,0.45f));
                var coin=CurrencyUI.Icon(plate.transform,"coin",cab?16:15,cab?10:7,80);
                var text=NewText("Reward",plate.transform,RewardText(0),36,cab?art.gold:CurrencyUI.Cream,true);TopLeft(text.rectTransform,cab?112:95,14,cab?310:315,70);text.raycastTarget=false;
                var group=CurrencyFx.Group(plate.gameObject);group.alpha=0f;
                CurrencyUI.Sound("Sfx_CoinEarn");
                StartCoroutine(CurrencyFx.Count(text,0,amount,Mathf.Clamp(0.25f+amount*0.0008f,0.25f,0.8f),RewardText));
                StartCoroutine(CurrencyFx.Spin(coin.transform,0.5f));
                // in: rises and swells in; hold; out: lifts and fades (the hold only counts while nothing covers the toast)
                for(float e=0f;e<0.26f;e+=CurrencyFx.Dt)
                {
                    if(plate==null)break;
                    float k=CurrencyFx.OutCubic(e/0.26f);
                    group.alpha=k;
                    plate.rectTransform.localScale=Vector3.one*Mathf.LerpUnclamped(0.82f,1f,CurrencyFx.OutBack(e/0.3f,1.2f));
                    plate.rectTransform.anchoredPosition=home+new Vector2(0,-22f*(1f-k));
                    yield return null;
                }
                if(plate!=null){group.alpha=1f;plate.rectTransform.localScale=Vector3.one;plate.rectTransform.anchoredPosition=home;}
                float visible=0;while(visible<1.15f){if(!Covered)visible+=Time.unscaledDeltaTime;yield return null;}
                for(float e=0f;e<0.28f;e+=CurrencyFx.Dt)
                {
                    if(plate==null)break;
                    float k=CurrencyFx.OutCubic(e/0.28f);
                    group.alpha=1f-k;
                    plate.rectTransform.anchoredPosition=home+new Vector2(0,18f*k);
                    yield return null;
                }
                if(canvas!=null)Destroy(canvas.gameObject);
                activeToast=null;
            }
            showing=false;
        }
    }
}
