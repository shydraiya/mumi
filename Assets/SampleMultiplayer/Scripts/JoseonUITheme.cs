using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [CreateAssetMenu(menuName="Mumi/Joseon UI Theme")]
    public sealed class JoseonUITheme : ScriptableObject
    {
        public Color ink=new Color(.055f,.105f,.12f);
        public Color paper=new Color(.94f,.895f,.79f);
        public Color paperLight=new Color(.98f,.95f,.87f);
        public Color muted=new Color(.42f,.43f,.37f);
        public Color gold=new Color(.67f,.55f,.34f);
        public Color vermilion=new Color(.56f,.20f,.15f);
        public Sprite[] portraits=new Sprite[4];
        public string[] descriptions={"고을을 다스리는 사또", "마을에 자리 잡은 남편", "가족의 곁을 지키는 아내", "가람현의 기생"};
    }
}
