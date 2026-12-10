using UnityEngine;

public partial class Boss2Combat
{
    [System.Serializable]
    private class SpriteSizeAdjustment
    {
        public Sprite sprite;
        [Min(.01f)] public float scale=1;
    }
    [Header("Sprite size calibration — hanging body reference")]
    [SerializeField] private Vector3 referenceVisualScale=new Vector3(1.235f,1.235f,1.235f);
    [SerializeField] private SpriteSizeAdjustment[] spriteSizeAdjustments=new SpriteSizeAdjustment[0];
    private Vector3 ScaleForSprite(Sprite sprite)
    {
        float correction=1;
        foreach(var adjustment in spriteSizeAdjustments)
            if(adjustment!=null && adjustment.sprite==sprite){correction=adjustment.scale;break;}
        return SharedVisualScale*correction;
    }
}
