using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// World Space -canvaksen nappi, jota painetaan katseella (CameraInteract).
// Lisää tämä UI-napin objektiin (esim. Image). Collider luodaan automaattisesti napin kokoiseksi.
[RequireComponent(typeof(RectTransform))]
public class UIGazeButton : Interactive
{
    [Tooltip("Mitä painallus tekee, esim. InfoPanelController.NextPage")]
    public UnityEvent onPressed;

    [Header("Korostus")]
    [Tooltip("Väritettävä kuva. Tyhjänä käytetään tämän objektin Imagea.")]
    public Graphic targetGraphic;
    public Color normalColor = new Color(0.2f, 0.2f, 0.2f, 0.9f);
    public Color highlightColor = new Color(0.9f, 0.55f, 0.1f, 1f);
    public Color pressedColor = Color.white;
    public float pressFlashTime = 0.15f;

    [Header("Ääni")]
    [Tooltip("Valinnainen klikkausääni")]
    public AudioClip clickClip;
    [Range(0f, 1f)] public float clickVolume = 0.7f;

    BoxCollider box;
    AudioSource audioSource;
    float flashUntil;

    void Awake()
    {
        if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
        box = GetComponent<BoxCollider>();
        if (box == null) box = gameObject.AddComponent<BoxCollider>();
        FitCollider();

        if (clickClip != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }
    }

    // Collider napin RectTransformin kokoiseksi (canvaksen skaalaus tulee transformista)
    void FitCollider()
    {
        Rect r = ((RectTransform)transform).rect;
        box.center = new Vector3(r.center.x, r.center.y, 0f);
        box.size = new Vector3(r.width, r.height, 10f);
    }

    void OnRectTransformDimensionsChange()
    {
        if (box) FitCollider();
    }

    // CameraInteract kutsuu tätä SendMessage("Interact") -kutsulla
    public new void Interact()
    {
        flashUntil = Time.time + pressFlashTime;
        if (audioSource) audioSource.PlayOneShot(clickClip, clickVolume);
        onPressed?.Invoke();
    }

    void Update()
    {
        if (targetGraphic == null) return;
        if (Time.time < flashUntil) targetGraphic.color = pressedColor;
        else targetGraphic.color = CameraInteract.selected == this ? highlightColor : normalColor;
    }
}
