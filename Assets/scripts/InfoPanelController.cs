using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

// Infopaneeli, jossa on useita tekstisivuja kahdella kielellä (englanti/suomi).
// - NextPage()/PreviousPage() vaihtavat sivua, ToggleLanguage() vaihtaa kieltä (UIGazeButtonien On Pressed).
// - Paneeli piiloutuu räjähdyksen ajaksi ja palaa sen jälkeen ensimmäiselle "vain räjähdyksen jälkeen" -sivulle.
public class InfoPanelController : MonoBehaviour
{
    public enum Language { English, Finnish }
    public enum HideTrigger { Explosion, SirenStart }

    [Header("Tekstikentät")]
    public TMP_Text titleText;
    public TMP_Text bodyText;
    [Tooltip("Sivunumero, esim. \"1 / 2\" (valinnainen)")]
    public TMP_Text pageNumberText;
    [Tooltip("Seuraava-napin teksti (valinnainen)")]
    public TMP_Text nextButtonLabel;
    [Tooltip("Kielinapin teksti (valinnainen)")]
    public TMP_Text languageButtonLabel;

    [Header("Fonttikoot")]
    public float titleFontSize = 34f;
    [Tooltip("Leipätekstin enimmäiskoko. Jos teksti ei mahdu, se pienenee automaattisesti minBodyFontSize asti.")]
    public float bodyFontSize = 26f;
    public float minBodyFontSize = 16f;
    public float smallFontSize = 22f;

    [Header("Kieli")]
    public Language language = Language.English;
    [Tooltip("Muistaa valitun kielen seuraavalla käynnistyskerralla")]
    public bool rememberLanguage = true;

    [Header("Piilotus räjähdyksen ajaksi")]
    [Tooltip("Tyhjänä haetaan skenestä automaattisesti")]
    public SirenController siren;
    [Tooltip("Tyhjänä haetaan skenestä automaattisesti")]
    public NuclearExplosionController explosion;
    [Tooltip("Explosion = piiloutuu räjähdyshetkellä, SirenStart = jo kun nappia painetaan ja sireeni alkaa")]
    public HideTrigger hideOn = HideTrigger.Explosion;
    [Tooltip("Kuinka monta sekuntia räjähdyksen jälkeen paneeli palaa")]
    public float showDelayAfterExplosion = 12f;
    public float fadeTime = 0.6f;

    [Header("Takaisin alkuun")]
    [Tooltip("Viimeisen sivun \"Back to start\" -painallus räjähdyksen jälkeen vapauttaa pysäytetyn sienipilven " +
             "(NuclearExplosionController.ReleaseHold) ja piilottaa sivun 3 taas")]
    public bool releaseExplosionOnBackToStart = true;
    [Tooltip("Kutsutaan, kun räjähdyksen jälkeen palataan alkuun (esim. muiden asioiden nollaukseen)")]
    public UnityEvent onBackToStart;

    [System.Serializable]
    public class Page
    {
        public string titleEn;
        [TextArea(4, 20)] public string bodyEn;
        public string titleFi;
        [TextArea(4, 20)] public string bodyFi;
        [Tooltip("Sivu näytetään vasta, kun pommi on räjähtänyt")]
        public bool onlyAfterExplosion;
    }

    // Huom: uusi kenttänimi, jotta skeneen aiemmin tallennetut 2 sivua eivät jyrää näitä oletuksia
    public Page[] localizedPages =
    {
        new Page
        {
            titleEn = "Instructions",
            bodyEn =
                "Welcome! In this experience you witness a nuclear explosion from a safe distance.\n\n" +
                "<b>Look around</b> by turning your head.\n\n" +
                "<b>To press a button</b>, point the dot in the middle of your view at it and " +
                "<b>tilt your head to the side</b> until the circle fills up.\n\n" +
                "Press <b>Next</b> to see what will happen.",
            titleFi = "Ohjeet",
            bodyFi =
                "Tervetuloa! Tässä kokemuksessa näet ydinräjähdyksen turvallisen matkan päästä.\n\n" +
                "<b>Katsele ympärillesi</b> kääntämällä päätäsi.\n\n" +
                "<b>Painaaksesi nappia</b> osoita näkymän keskellä olevalla pisteellä nappia ja " +
                "<b>kallista päätäsi sivulle</b>, kunnes ympyrä täyttyy.\n\n" +
                "Paina <b>Seuraava</b> nähdäksesi, mitä tapahtuu.",
        },
        new Page
        {
            titleEn = "What happens",
            bodyEn =
                "<b>1. Press the button</b> - find the launch button and press it.\n\n" +
                "<b>2. Alarm</b> - a civil defence siren sounds, then everything goes quiet.\n\n" +
                "<b>3. Explosion</b> - watch the flash, the shockwave and the mushroom cloud. This panel hides during the explosion.\n\n" +
                "<b>4. Info window</b> - afterwards this panel returns with facts about what you saw.\n\n" +
                "<b>5. Start over</b> - press <b>Restart</b> to experience it again.",
            titleFi = "Mitä tapahtuu",
            bodyFi =
                "<b>1. Paina nappia</b> - etsi laukaisunappi ja paina sitä.\n\n" +
                "<b>2. Hälytys</b> - väestöhälytin soi, minkä jälkeen kaikki hiljenee.\n\n" +
                "<b>3. Räjähdys</b> - katso välähdys, paineaalto ja sienipilvi. Tämä paneeli piiloutuu räjähdyksen ajaksi.\n\n" +
                "<b>4. Tietoikkuna</b> - räjähdyksen jälkeen paneeli palaa ja kertoo, mitä näit.\n\n" +
                "<b>5. Aloita alusta</b> - paina <b>Aloita alusta</b> -nappia kokeaksesi sen uudelleen.",
        },
        new Page
        {
            onlyAfterExplosion = true,
            titleEn = "What you just saw",
            bodyEn =
                "<b>The explosion</b>\n" +
                "The flash comes first: the fireball is hotter than the surface of the Sun and can burn skin kilometres away. " +
                "The shockwave travels slower, at about the speed of sound, so it arrives seconds later. " +
                "The mushroom cloud forms as the hot fireball rises and pulls dust and smoke up with it.\n\n" +
                "<b>Nuclear weapons in history</b>\n" +
                "• 1945: the first test explosion, Trinity, in the USA (16 July).\n" +
                "• Hiroshima (6 Aug) and Nagasaki (9 Aug) 1945 are the only times nuclear weapons have been used in war. " +
                "By the end of 1945 an estimated 110 000-210 000 people had died.\n" +
                "• Over 2 000 test explosions have been made since. The largest, the Soviet Tsar Bomba (1961), " +
                "was about 3 000 times as powerful as the Hiroshima bomb.\n" +
                "• Today nine countries have nuclear weapons.",
            titleFi = "Mitä juuri näit",
            bodyFi =
                "<b>Räjähdys</b>\n" +
                "Ensin tulee välähdys: tulipallo on kuumempi kuin Auringon pinta ja voi polttaa ihoa kilometrien päässä. " +
                "Paineaalto kulkee hitaammin, suunnilleen äänen nopeudella, joten se saapuu vasta sekuntien päästä. " +
                "Sienipilvi syntyy, kun kuuma tulipallo nousee ja imee pölyä ja savua mukanaan ylös.\n\n" +
                "<b>Ydinaseet historiassa</b>\n" +
                "• 1945: ensimmäinen koeräjäytys, Trinity, Yhdysvalloissa (16.7.).\n" +
                "• Hiroshima (6.8.) ja Nagasaki (9.8.) 1945 ovat ainoat kerrat, kun ydinaseita on käytetty sodassa. " +
                "Vuoden 1945 loppuun mennessä arviolta 110 000-210 000 ihmistä oli kuollut.\n" +
                "• Sen jälkeen on tehty yli 2 000 koeräjäytystä. Suurin, Neuvostoliiton Tsar Bomba (1961), " +
                "oli noin 3 000 kertaa Hiroshiman pommia voimakkaampi.\n" +
                "• Nykyään ydinaseita on yhdeksällä valtiolla.",
        },
    };

    [Header("Napit")]
    public string nextEn = "Next >";
    public string nextFi = "Seuraava >";
    public string backToStartEn = "< Back to start";
    public string backToStartFi = "< Alkuun";
    [Tooltip("Kielinapissa näytetään aina se kieli, johon napista vaihdetaan")]
    public string switchToFinnishLabel = "Suomeksi";
    public string switchToEnglishLabel = "In English";

    const string LanguagePrefKey = "InfoPanel.Language";

    public int CurrentPage { get; private set; }
    public bool HasExploded { get; private set; }
    public bool IsHidden { get; private set; }

    CanvasGroup group;
    Collider[] buttonColliders;
    bool sirenWasRunning;
    Coroutine fadeRoutine;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        if (rememberLanguage && PlayerPrefs.HasKey(LanguagePrefKey))
            language = (Language)PlayerPrefs.GetInt(LanguagePrefKey);

        if (siren == null) siren = FindFirstObjectByType<SirenController>();
        if (explosion == null) explosion = FindFirstObjectByType<NuclearExplosionController>();
        ApplyFontSizes();
    }

    void OnEnable()
    {
        if (siren != null) siren.OnExploded += HandleExploded;
    }

    void OnDisable()
    {
        if (siren != null) siren.OnExploded -= HandleExploded;
    }

    void Start() => ShowPage(0);

    void Update()
    {
        // Sireenin alku tunnistetaan IsRunning-muutoksesta (SirenControllerissa ei ole alku-eventtiä)
        if (siren == null) return;
        bool running = siren.IsRunning;
        if (running && !sirenWasRunning && hideOn == HideTrigger.SirenStart) Hide();
        sirenWasRunning = running;
    }

    // ---------- Sivut ----------

    bool IsAvailable(int i) => !localizedPages[i].onlyAfterExplosion || HasExploded;

    int LastAvailablePage()
    {
        for (int i = localizedPages.Length - 1; i >= 0; i--) if (IsAvailable(i)) return i;
        return 0;
    }

    public void NextPage()
    {
        if (localizedPages.Length == 0) return;
        // Viimeiseltä sivulta räjähdyksen jälkeen: takaisin alkuun
        if (HasExploded && CurrentPage >= LastAvailablePage())
        {
            BackToStart();
            return;
        }
        int i = CurrentPage;
        do { i = (i + 1) % localizedPages.Length; } while (!IsAvailable(i) && i != CurrentPage);
        ShowPage(i);
    }

    public void BackToStart()
    {
        if (releaseExplosionOnBackToStart && explosion != null) explosion.ReleaseHold();
        HasExploded = false; // sivu 3 piiloon, kunnes pommi räjähtää uudelleen
        onBackToStart?.Invoke();
        ShowPage(0);
    }

    public void PreviousPage()
    {
        if (localizedPages.Length == 0) return;
        int i = CurrentPage;
        do { i = (i - 1 + localizedPages.Length) % localizedPages.Length; } while (!IsAvailable(i) && i != CurrentPage);
        ShowPage(i);
    }

    public void ShowPage(int index)
    {
        if (localizedPages.Length == 0) return;
        CurrentPage = Mathf.Clamp(index, 0, localizedPages.Length - 1);
        Refresh();
    }

    // ---------- Kieli ----------

    public void ToggleLanguage() =>
        SetLanguage(language == Language.English ? Language.Finnish : Language.English);

    public void SetEnglish() => SetLanguage(Language.English);
    public void SetFinnish() => SetLanguage(Language.Finnish);

    public void SetLanguage(Language lang)
    {
        language = lang;
        if (rememberLanguage) PlayerPrefs.SetInt(LanguagePrefKey, (int)lang);
        Refresh();
    }

    void Refresh()
    {
        Page p = localizedPages[CurrentPage];
        bool fi = language == Language.Finnish;
        string title = fi ? p.titleFi : p.titleEn;
        string body = fi ? p.bodyFi : p.bodyEn;

        if (titleText) titleText.text = title;
        if (bodyText) bodyText.text = titleText ? body : $"<size=130%><b>{title}</b></size>\n\n{body}";

        // Sivunumero lasketaan vain tällä hetkellä saatavilla olevista sivuista
        if (pageNumberText)
        {
            int shown = 0, total = 0;
            for (int i = 0; i < localizedPages.Length; i++)
            {
                if (!IsAvailable(i)) continue;
                total++;
                if (i <= CurrentPage) shown++;
            }
            pageNumberText.text = $"{shown} / {total}";
        }

        if (nextButtonLabel)
        {
            bool last = CurrentPage >= LastAvailablePage();
            nextButtonLabel.text = last ? (fi ? backToStartFi : backToStartEn) : (fi ? nextFi : nextEn);
        }
        if (languageButtonLabel) languageButtonLabel.text = fi ? switchToEnglishLabel : switchToFinnishLabel;
    }

    void ApplyFontSizes()
    {
        if (titleText) titleText.fontSize = titleFontSize;
        if (bodyText)
        {
            // Automaattinen pienennys, jotta pitkä sivu (esim. sivu 3) mahtuu paneeliin
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMax = bodyFontSize;
            bodyText.fontSizeMin = minBodyFontSize;
        }
        if (pageNumberText) pageNumberText.fontSize = smallFontSize;
        CenterButtonLabel(nextButtonLabel);
        CenterButtonLabel(languageButtonLabel);
    }

    // Napin teksti venytetään koko napin kokoiseksi ja keskitetään molempiin suuntiin.
    // Jos teksti ei mahdu (esim. "< Back to start"), se pienenee automaattisesti.
    void CenterButtonLabel(TMP_Text label)
    {
        if (!label) return;
        var rt = label.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;

        label.margin = new Vector4(8f, 0f, 8f, 0f);
        label.horizontalAlignment = HorizontalAlignmentOptions.Center;
        label.verticalAlignment = VerticalAlignmentOptions.Middle;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMax = smallFontSize;
        label.fontSizeMin = 12f;
    }

    // ---------- Piilotus ja paluu ----------

    void HandleExploded()
    {
        HasExploded = true;
        if (hideOn == HideTrigger.Explosion) Hide();
        StartCoroutine(ShowAfterExplosion());
    }

    IEnumerator ShowAfterExplosion()
    {
        yield return new WaitForSeconds(showDelayAfterExplosion);
        // Avataan ensimmäinen räjähdyksen jälkeinen sivu (sivu 3)
        int first = 0;
        for (int i = 0; i < localizedPages.Length; i++)
            if (localizedPages[i].onlyAfterExplosion) { first = i; break; }
        ShowPage(first);
        Show();
    }

    public void Hide() => SetVisible(false);
    public void Show() => SetVisible(true);

    void SetVisible(bool visible)
    {
        IsHidden = !visible;
        // Piilotettuja nappeja ei saa voida painaa katseella.
        // Haetaan tässä eikä Awakessa, koska UIGazeButton luo colliderinsa omassa Awakessaan.
        buttonColliders = GetComponentsInChildren<Collider>(true);
        foreach (var c in buttonColliders) if (c) c.enabled = visible;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(Fade(visible ? 1f : 0f));
    }

    IEnumerator Fade(float target)
    {
        float start = group.alpha;
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / fadeTime));
            yield return null;
        }
        group.alpha = target;
    }
}
