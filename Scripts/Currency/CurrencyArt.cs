using UnityEngine;
namespace Lampara.Currency
{
    public class CurrencyArt : ScriptableObject
    {
        public Sprite coin,insight,compass,oil,lens;
        public static CurrencyArt Instance=>Resources.Load<CurrencyArt>("Settings/CurrencyArt");
        public Sprite Icon(string id)=>id=="insight"?insight:id=="compass"?compass:id=="oil"?oil:id=="lens"?lens:coin;
    }
}
