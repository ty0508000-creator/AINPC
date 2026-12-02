using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>플레이어 피격 안내와 무적 점멸을 소유한다. 생성한 Canvas는 플레이어와 함께 정리한다.</summary>
public sealed class CombatReadability : MonoBehaviour
{
    PlayerStats stats;
    SpriteRenderer sprite;
    Color normal;
    GameObject canvasOwner;
    TMP_Text notice;
    RectTransform directionMark;
    float noticeUntil, warningUntil;
    bool flashing;

    void Awake() { stats=GetComponent<PlayerStats>(); sprite=GetComponent<SpriteRenderer>(); }
    void EnsureUI()
    {
        if(canvasOwner!=null)return;
        canvasOwner=new GameObject("Combat feedback",typeof(Canvas),typeof(CanvasScaler));
        canvasOwner.transform.SetParent(transform,false);
        var canvas=canvasOwner.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=215;
        var scaler=canvasOwner.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080);
        var go=new GameObject("Damage source",typeof(RectTransform),typeof(TextMeshProUGUI));
        go.transform.SetParent(canvasOwner.transform,false);
        notice=go.GetComponent<TextMeshProUGUI>();
        notice.font=Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        notice.fontSize=25;notice.alignment=TextAlignmentOptions.Center;notice.raycastTarget=false;
        notice.rectTransform.anchorMin=notice.rectTransform.anchorMax=new Vector2(.5f,.75f);
        notice.rectTransform.sizeDelta=new Vector2(760,60);
        var marker=new GameObject("Damage direction",typeof(RectTransform),typeof(Image));
        marker.transform.SetParent(canvasOwner.transform,false);
        directionMark=(RectTransform)marker.transform;directionMark.sizeDelta=new Vector2(15,15);
        var image=marker.GetComponent<Image>();image.color=new Color(.9f,.2f,.15f);image.raycastTarget=false;
        directionMark.gameObject.SetActive(false);
    }
    public void Hit(Vector2 source,int damage,string label)
    {
        EnsureUI();
        notice.text=label+"  −"+damage;notice.color=new Color(1,.65f,.5f);
        noticeUntil=Time.time+1.1f;
        Vector2 dir=source-(Vector2)transform.position;
        var camera=Camera.main;
        if(camera!=null)
        {
            Vector2 screenOrigin=camera.WorldToScreenPoint(transform.position);
            Vector2 screenSource=camera.WorldToScreenPoint(source);
            dir=screenSource-screenOrigin;
        }
        dir=dir.sqrMagnitude>.001f?dir.normalized:Vector2.up;
        directionMark.anchoredPosition=dir*115;
        directionMark.localRotation=Quaternion.Euler(0,0,45);
        directionMark.gameObject.SetActive(true);
        if(sprite!=null && !flashing){normal=sprite.color;flashing=true;}
    }
    public void Warn(string label)
    {
        if(Time.time<noticeUntil || Time.time<warningUntil)return;
        EnsureUI();notice.text="위험 · "+label;notice.color=new Color(1,.72f,.3f);
        warningUntil=Time.time+.55f;
    }
    void LateUpdate()
    {
        if(stats==null)return;
        if(flashing && sprite!=null)
        {
            if(stats.InvulnerabilityRemaining>0 && stats.IsAlive)
                sprite.color=new Color(normal.r,normal.g,normal.b,Mathf.FloorToInt(Time.time*18)%2==0?.35f:normal.a);
            else {sprite.color=normal;flashing=false;}
        }
        if(canvasOwner==null)return;
        bool paused=Time.timeScale==0 || DialogueManager.IsDialogueOpen || RpgUI.IsOpen || PauseMenuUI.IsOpen || SaveSlotPanel.IsOpen;
        canvasOwner.SetActive(!paused && stats.IsAlive);
        if(Time.time>=noticeUntil && Time.time>=warningUntil)notice.text="";
        directionMark.gameObject.SetActive(Time.time<noticeUntil);
    }
    void OnDisable(){if(flashing&&sprite!=null)sprite.color=normal;flashing=false;if(canvasOwner!=null)canvasOwner.SetActive(false);}
    void OnDestroy(){if(canvasOwner!=null)Destroy(canvasOwner);}
}
