using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.UI;
using static Lampara.Achievements.AchievementUI;
namespace Lampara.Currency
{
    public static class CurrencyUI
    {
        public static readonly Color Cream=new Color32(243,232,207,255);
        public static Canvas Canvas(string name,int order)
        {
            var go=new GameObject(name,typeof(RectTransform));var c=go.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=order;
            var s=go.AddComponent<CanvasScaler>();s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=new Vector2(1920,1080);s.matchWidthOrHeight=1;
            go.AddComponent<GraphicRaycaster>();return c;
        }
        public static Button Plate(Transform parent,string name,string word,float x,float y,float w,float h,Action click,bool primary=true)
        {
            var image=NewImage(name,parent,AchievementArt.Instance.plaque,Color.white);TopLeft(image.rectTransform,x,y,w,h);
            image.raycastTarget=true;var b=image.gameObject.AddComponent<Button>();b.onClick.AddListener(()=>click());
            var label=NewText("Label",image.transform,word,36,primary?ButtonPlate.PrimaryText:ButtonPlate.SecondaryText,!primary);Stretch(label.rectTransform,new Vector4(22,4,22,9));Fit(label,28,36,false);
            ButtonPlate.Style(image,label,primary);HitAreaMin.On(image,0,90,5);return b;
        }
        public static Image Icon(Transform parent,string id,float x,float y,float size)
        {
            var image=NewImage("Icon_"+id,parent,CurrencyArt.Instance?.Icon(id),Color.white);TopLeft(image.rectTransform,x,y,size,size);image.preserveAspect=true;image.raycastTarget=false;return image;
        }
        private static Sprite glow;
        /// <summary>Fix_GQ: a soft round light made in code (white, fading to nothing at the edge); tint it with the Image colour.</summary>
        public static Sprite Glow()
        {
            if(glow!=null)return glow;
            const int n=128;var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){name="CurrencyGlow",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            var px=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float d=Mathf.Sqrt((x-63.5f)*(x-63.5f)+(y-63.5f)*(y-63.5f))/63.5f;float a=Mathf.Clamp01(1f-d);a=a*a*(3f-2f*a);
                px[y*n+x]=new Color32(255,255,255,(byte)(a*a*255f));
            }
            tex.SetPixels32(px);tex.Apply(false,true);
            glow=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(0.5f,0.5f),100f);glow.hideFlags=HideFlags.HideAndDontSave;return glow;
        }
        public static Image Light(Transform parent,string name,float x,float y,float size,Color color)
        {
            var image=NewImage(name,parent,Glow(),color);TopLeft(image.rectTransform,x,y,size,size);image.raycastTarget=false;return image;
        }
        public static void Sound(string id)
        {
            if(!Wallet.Enabled)return;
            Lampara.FX.JuiceAudio.Play(Lampara.FX.SfxFiles.Get(id)??Lampara.FX.JuiceSfx.DiscoverySting(),0.45f);
        }
        public static void Completion(GameObject panel,int earned)
        {
            if(!Wallet.Enabled||panel==null)return;
            var text=NewText("DemoRealesEarned",panel.transform,"Reales Earned: +0",34,Lampara.UI.UiCard.Ink,Lampara.UI.UiCard.LightText);
            text.rectTransform.anchorMin=text.rectTransform.anchorMax=new Vector2(0.5f,0.40f);text.rectTransform.sizeDelta=new Vector2(750,55);text.rectTransform.anchoredPosition=Vector2.zero;text.raycastTarget=false;
            CurrencyFxHost.Run(CurrencyFx.Count(text,0,earned,Mathf.Clamp(0.4f+earned*0.003f,0.4f,1.2f),n=>"Reales Earned: +"+n));
            CurrencyFxHost.Run(CurrencyFx.PopIn(text.transform,0.85f,0.4f));
        }
    }
}
