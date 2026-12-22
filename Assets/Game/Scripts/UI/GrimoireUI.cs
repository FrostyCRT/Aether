using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-11-15, chantier Grimoire - emplacement choisi par l'utilisateur : « icône de livre en bas à gauche de
// l'Accueil », en face du bouton œil, pas de nouvelle page) - posé sous MenuPanel (page Accueil), construit par le code comme
// LastRunPanel. Un bouton rond (livre) ouvre une fenêtre par-dessus le menu :
//  - en-tête : titre, nombre de découvertes, éclats déjà récupérés ;
//  - trois rangées : Cartes (11), Fusions (6), Boss (3). Une entrée non découverte est une silhouette sombre avec « ??? » et
//    sa prime ; découverte, elle montre son icône (portrait pour les boss) et son nom.
// Fermeture : croix, clic hors de la fenêtre, Échap / B. La règle des découvertes et les primes sont dans Grimoire.cs.
//
// REFONTE (2026-11-22, demandes de l'utilisateur) :
//  - la prime ne tombe plus toute seule : un bouton « Récupérer » apparaît sous chaque découverte (plus satisfaisant), et une
//    pastille sur le bouton livre compte les primes qui attendent ;
//  - fenêtre agrandie et aérée (1600 x 960) ; le texte d'aide du bas est retiré ;
//  - au survol d'une entrée, une fiche s'ouvre : icône à gauche, nom et description à droite, récompense en bas ;
//  - croix de fermeture animée comme celle de la fiche d'un nœud de l'arbre (CloseButtonHover : disque rouge + grossissement) ;
//  - couleurs « nuit arcane » (choix de l'utilisateur, pour sortir du duo marron/doré omniprésent) : fond bleu nuit violacé,
//    rubriques lavande, primes et boutons en bleu éclat ; l'or ne reste que pour le titre et le cadre en laiton.
//
// REFONTE (2026-12-20, demande utilisateur : textes plus professionnels, moins de vide) : deux colonnes. À gauche la collection
// (cartes, fusions, boss en grand), à droite la fiche de l'entrée choisie, toujours visible (voir « fiche » plus bas). La petite
// fiche qui s'ouvrait par-dessus est supprimée ; le bouton « Récupérer » est dans la fiche, « Tout récupérer » en haut à gauche.
public class GrimoireUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset _titleFont;   // Bangers (titres)
    [SerializeField] private Sprite _eclatIcon;
    [Tooltip("Cartes puis fusions, dans l'ordre d'affichage (les fusions sont reconnues à leur type).")]
    [SerializeField] private UpgradeData[] _upgrades;
    [Tooltip("Portraits des boss 1, 2, 3 (rendus depuis leurs modèles 3D).")]
    [SerializeField] private Sprite[] _bossPortraits = new Sprite[3];
    [SerializeField] private string[] _bossNames = { "Le Dragon de Mana", "Le Cerf Ancestral", "La Source Corrompue" };

    private const float ButtonSize = 56f, Margin = 14f;
    private static readonly Vector2 WindowSize = new Vector2(FrameMargin * 2f + 1648f, 151f + 800f + FrameMargin);
    private static readonly string[] BossTimes = { "5:00", "10:00", "15:00" };
    // RÉÉCRIT (2026-12-20, retour utilisateur : descriptions pas professionnelles, tonalité) - ton d'un bestiaire : troisième
    // personne, présent, phrases sobres et concrètes (retour du 2026-12-07 toujours valable : pas de morsure, pas de vocabulaire
    // « trop IA »). Une note sur la créature, ses attaques, puis un conseil : seul le conseil s'adresse au joueur. Contenu vérifié
    // dans BossBase / BossDeer / BossCorruptedSource.
    private static readonly string[] BossRoles = { "Prédateur des cieux", "Gardien de la forêt", "Origine de la corruption" };
    private static readonly string[] BossLore =
    {
        "Ce grand dragon se nourrit de mana et s'installe là où il est le plus concentré. Il chasse seul et ne laisse aucune proie quitter son territoire.",
        "Ce cerf veille sur la forêt depuis des siècles. La corruption l'a rendu agressif : il attaque désormais tous ceux qui s'en approchent.",
        "Cette source de mana alimentait autrefois toute la région. Une fois corrompue, elle a pris vie sous la forme d'un lotus géant, et le mal s'est répandu avec ses eaux.",
    };
    private static readonly string[][] BossAttacks =
    {
        new[]
        {
            "Venin", "Le dragon projette une salve de venin tout autour de lui.",
            "Charge", "Il prend de l'élan, puis fonce sur le héros.",
        },
        new[]
        {
            "Spirale", "Le cerf tire sans interruption des spores en spirale.",
            "Bond", "Il bondit et retombe lourdement sur le héros.",
            "Furie", "À la moitié de sa vie, il accélère. Sous 30 % de vie, il tire et bondit plus souvent.",
        },
        new[]
        {
            "Cristaux", "Les cristaux qui entourent la Source tirent plusieurs salves.",
            "Frappe", "Elle se dresse de toute sa hauteur, puis frappe le sol à l'endroit visé.",
            "Onde", "Une vague part de la mare et ralentit fortement le héros.",
            "Poursuite", "Si le héros s'éloigne trop, elle déplace sa mare pour le rattraper.",
            "Écho", "À la moitié de sa vie, elle invoque l'écho du Dragon ou du Cerf.",
            "Implosion", "La Source Corrompue peut aussi attirer le héros vers son cœur avant d'exploser.",
        },
    };
    private static readonly string[] BossTip =
    {
        "Sa charge suit une ligne droite. Esquivez-la par le côté.",
        "Il retombe là où vous étiez. Restez en mouvement.",
        "Le Dash annule l'attraction de l'Implosion. Gardez-le en réserve.",
    };
    private static readonly Color[] BossTints = { new Color(0.16f, 0.62f, 0.68f), new Color(0.22f, 0.42f, 0.95f), new Color(0.85f, 0.28f, 0.55f) };

    // palette « nuit arcane »
    private static readonly Color Night = new Color(0.068f, 0.062f, 0.118f, 1f);
    private static readonly Color NightRaised = new Color(0.125f, 0.112f, 0.215f, 1f);
    private static readonly Color PageBack = new Color(0.092f, 0.083f, 0.160f, 1f);
    private static readonly Color PageDark = new Color(0.055f, 0.050f, 0.100f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.36f, 1f);
    private static readonly Color Lavender = new Color(0.76f, 0.72f, 0.98f, 1f);
    private static readonly Color TextColor = new Color(0.93f, 0.91f, 0.98f, 1f);
    private static readonly Color Muted = new Color(0.60f, 0.58f, 0.74f, 0.9f);
    private static readonly Color EclatText = new Color(0.62f, 0.86f, 1f, 1f);
    private static readonly Color ClaimBlue = new Color(0.20f, 0.50f, 0.95f, 1f);
    private static readonly Color Locked = new Color(0.03f, 0.03f, 0.06f, 0.92f);

    public static bool IsOpen { get; private set; }

    private Canvas _rootCanvas;
    private GameObject _window;
    private CanvasGroup _windowGroup;
    private RectTransform _panel;
    private TextMeshProUGUI _progress;
    private readonly List<Tile> _tiles = new List<Tile>();
    private Coroutine _anim;

    // pastille du bouton livre (primes à récupérer)
    private RectTransform _badge;
    private TextMeshProUGUI _badgeText;
    private float _badgeCheck;
    private int _badgeCount = -1;
    private TextMeshProUGUI _accessLabel;   // libellé du bouton d'accès, réécrit au changement de langue

    private RectTransform _page;
    private GameObject _claimAll;
    private Tile _shown;   // entrée affichée à droite

    private class Tile
    {
        public string id, name, hint;
        public int eclats, boss = -1;      // boss : 0 à 2, -1 pour une carte ou une fusion
        public UpgradeData upgrade;        // carte ou fusion
        public Color tint;                 // halo derrière l'illustration
        public Sprite sprite;
        public Image icon, frame, halo;
        public Image[] ring;               // anneau (médaille) ou les 4 bords (boss)
        public TextMeshProUGUI label;
        public GameObject dot;             // point bleu : prime à récupérer
        public bool discovered, claimed;
    }

    private void Start()
    {
        _rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
        BuildButton();
        Loc.Changed += OnLanguageChanged;
    }

    private void OnDestroy()
    {
        Loc.Changed -= OnLanguageChanged;
        IsOpen = false;
    }

    private void OnDisable()
    {
        if (_window != null && _window.activeSelf) Close(instant: true);   // changement de page : la fenêtre ne reste pas ouverte
    }

    private void OnLanguageChanged()
    {
        _badgeCount = -1;
        if (_accessLabel != null) _accessLabel.text = Loc.T("Grimoire");   // CORRIGÉ (2026-12-05) : restait dans l'ancienne langue
        if (_window == null) return;
        Destroy(_window);
        _window = null;
        _content = null;
        _contentGroup = null;
        _shown = null;
        _tiles.Clear();
        if (IsOpen) { IsOpen = false; Open(); }
    }

    private void Update()
    {
        UpdateBadge();
        if (!IsOpen) return;
        if (GameInput.BackDown())
        {
            Close(instant: false);
            return;
        }
        TickPage();
        PulseClaimable();
    }

    // ---- bouton d'accès ---------------------------------------------------------------------------------------------------
    // CHANGÉ (2026-11-22, demande utilisateur : « le petit bouton en bas à gauche n'est pas très visible ») - grand bouton
    // illustré en haut à droite de l'Accueil (en face de la carte Dernière partie) : l'image d'un grimoire ouvert
    // (Assets/Resources/Grimoire/GrimoireBook.png, générée par l'utilisateur ; à défaut, le livre dessiné en code sur un
    // disque), un halo violet qui respire derrière, le mot « Grimoire » dessous et la pastille des primes à récupérer.
    // Le grossissement au survol vient de ButtonHoverFX, comme pour tous les boutons du jeu.
    // (2026-11-22, retour utilisateur « un peu plus petit » : 250 x 204 -> 210 x 172)
    private const float AccessW = 210f, AccessArt = 172f;   // AccessArt = hauteur de l'image (livre 1024 x 837)
    private Image _accessGlow;

    private void BuildButton()
    {
        var go = new GameObject("GrimoireButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -14f);
        rt.sizeDelta = new Vector2(AccessW, AccessArt + 44f);
        var hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);   // zone cliquable invisible (image + mot)

        const float glow = AccessW * 1.3f;
        _accessGlow = NewImage("Glow", rt, TreeSprites.Glow, new Color(0.55f, 0.40f, 1f, 0.45f));
        Place(_accessGlow.rectTransform, (AccessW - glow) * 0.5f, -AccessArt * 0.5f + glow * 0.5f, glow, glow);

        Sprite art = LoadBookArt();
        Image book;
        if (art != null)
        {
            // l'image est recadrée au livre (plus large que haute) : elle remplit toute la largeur du bouton
            book = NewImage("Book", rt, art, Color.white);
            Place(book.rectTransform, 0f, 0f, AccessW, AccessArt);
        }
        else
        {
            // sans illustration : le livre dessiné en code, posé sur un disque sombre cerclé d'or
            const float d = 128f;
            Image disc = NewImage("Disc", rt, HudSprites.Disc, new Color(0.07f, 0.06f, 0.12f, 0.85f));
            Place(disc.rectTransform, (AccessW - d) * 0.5f, -(AccessArt - d) * 0.5f, d, d);
            Image ring = NewImage("Ring", disc.rectTransform, HudSprites.Ring, new Color(0.86f, 0.72f, 0.44f, 0.85f));
            Stretch(ring.rectTransform, 0f);
            book = NewImage("Book", disc.rectTransform, BookSprite, new Color(0.95f, 0.88f, 0.72f, 1f));
            Stretch(book.rectTransform, 26f);
        }
        book.preserveAspect = true;

        TextMeshProUGUI label = NewText("Label", rt, TitleFont, 32f, Gold, TextAlignmentOptions.Center);
        Place(label.rectTransform, -20f, -AccessArt + 4f, AccessW + 40f, 42f);
        label.text = Loc.T("Grimoire");
        label.fontStyle |= FontStyles.Bold;   // (2026-12-06, demande utilisateur) libellé sous le bouton en gras
        _accessLabel = label;
        label.outlineWidth = 0.26f;   // contour épais : le mot reste lisible sur les nuages clairs
        label.outlineColor = new Color32(24, 14, 40, 255);
        label.enableAutoSizing = true; label.fontSizeMax = 32f; label.fontSizeMin = 20f;

        var btn = go.GetComponent<Button>();
        var cb = btn.colors;
        // appui : même teinte que le survol et pas d'enfoncement (retour utilisateur : le « rebond » au clic déstabilisait)
        cb.normalColor = Color.white; cb.highlightedColor = new Color(1.15f, 1.1f, 1.2f, 1f); cb.pressedColor = cb.highlightedColor;
        cb.selectedColor = Color.white; cb.colorMultiplier = 1.15f; cb.fadeDuration = 0.1f;
        btn.colors = cb;
        btn.targetGraphic = book;
        btn.onClick.AddListener(Open);
        go.AddComponent<ButtonHoverFX>().PressDip = false;   // grossit au survol comme les autres, sans s'enfoncer au clic

        // pastille : nombre de primes à récupérer, en haut à droite de l'image
        Image badge = NewImage("Badge", rt, HudSprites.Disc, ClaimBlue);
        _badge = badge.rectTransform;
        _badge.anchorMin = _badge.anchorMax = new Vector2(0.5f, 1f);
        _badge.pivot = new Vector2(0.5f, 0.5f);
        _badge.anchoredPosition = new Vector2(AccessW * 0.40f, -AccessArt * 0.14f);
        _badge.sizeDelta = new Vector2(34f, 34f);
        Image badgeRing = NewImage("Ring", _badge, HudSprites.Ring, new Color(1f, 1f, 1f, 0.9f));
        Stretch(badgeRing.rectTransform, 0f);
        _badgeText = NewText("Count", _badge, GameFonts.Body, 19f, Color.white, TextAlignmentOptions.Center);
        Stretch(_badgeText.rectTransform, 0f);
        _badgeText.fontStyle = FontStyles.Bold;
        _badge.gameObject.SetActive(false);
    }

    // Illustration du bouton : un Sprite si l'image est importée comme Sprite, sinon la texture brute.
    private static Sprite LoadBookArt()
    {
        Sprite s = Resources.Load<Sprite>("Grimoire/GrimoireBook");
        if (s != null) return s;
        Texture2D tex = Resources.Load<Texture2D>("Grimoire/GrimoireBook");
        return tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }

    private void UpdateBadge()
    {
        if (_badge == null) return;
        _badgeCheck -= Time.unscaledDeltaTime;
        if (_badgeCheck <= 0f)
        {
            _badgeCheck = 0.5f;
            MetaProgressionManager meta = MetaProgressionManager.Instance;
            int n = meta != null ? meta.UnclaimedDiscoveries() : 0;
            if (n != _badgeCount)
            {
                _badgeCount = n;
                _badge.gameObject.SetActive(n > 0);
                _badgeText.text = n > 9 ? "9+" : n.ToString();
            }
        }
        if (_badgeCount > 0)
        {
            float s = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 3.2f);   // respiration discrète : quelque chose attend
            _badge.localScale = new Vector3(s, s, 1f);
        }
        if (_accessGlow != null)
        {
            // halo lent derrière le livre ; plus vif quand une prime attend
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.6f);
            float a = (_badgeCount > 0 ? 0.42f : 0.26f) + 0.14f * k;
            _accessGlow.color = new Color(0.55f, 0.40f, 1f, a * GameSettings.MenuEffectsFactor);
        }
    }

    // ---- fenêtre ---------------------------------------------------------------------------------------------------------
    public void Open()
    {
        if (IsOpen) return;
        if (_window == null) BuildWindow();
        Refresh();
        Tile entry = EntryToOpen();
        _shown = null;   // la fiche est toujours réécrite à l'ouverture
        Select(entry);
        IsOpen = true;
        _window.transform.SetAsLastSibling();
        _window.SetActive(true);
        FitToScreen();
        if (_anim != null) StopCoroutine(_anim);
        _anim = StartCoroutine(Fade(true));
    }

    // AJOUTÉ (2026-12-22, vérification 21:9) - écran ultra-large : le canevas (référence 1920 x 1080) n'y fait que ~932 de haut et
    // la fenêtre (995) dépassait en haut et en bas. Elle est réduite juste assez pour tenir avec 24 px de marge ; jamais agrandie.
    private float _fit = 1f;
    private void FitToScreen()
    {
        Canvas.ForceUpdateCanvases();
        Rect r = ((RectTransform)_window.transform).rect;
        _fit = 1f;
        if (r.height > 1f && r.width > 1f)
            _fit = Mathf.Min(1f, (r.height - 48f) / WindowSize.y, (r.width - 48f) / WindowSize.x);
        _panel.localScale = new Vector3(_fit, _fit, 1f);
    }

    private void Close(bool instant)
    {
        IsOpen = false;
        if (_window == null) return;
        if (_anim != null) StopCoroutine(_anim);
        if (instant || !isActiveAndEnabled) { _window.SetActive(false); return; }
        _anim = StartCoroutine(Fade(false));
    }

    private IEnumerator Fade(bool opening)
    {
        const float duration = 0.18f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float a = opening ? k : 1f - k;
            _windowGroup.alpha = a;
            float s = Mathf.Lerp(0.96f, 1f, opening ? 1f - (1f - k) * (1f - k) : 1f - k * 0.5f);
            _panel.localScale = new Vector3(s * _fit, s * _fit, 1f);
            yield return null;
        }
        _windowGroup.alpha = opening ? 1f : 0f;
        _panel.localScale = new Vector3(_fit, _fit, 1f);
        if (!opening) _window.SetActive(false);
        _anim = null;
    }

    private TMP_FontAsset TitleFont => _titleFont != null ? _titleFont : GameFonts.Body;

    // Colonnes de la fenêtre : la collection à gauche, la fiche de l'entrée choisie à droite.
    // MODIFIÉ (2026-12-21, retour utilisateur : « mal cadré, il faut le même écart en haut, en bas, à droite et à gauche ») - une
    // seule marge (FrameMargin) entre le cadre et le contenu sur les 4 côtés (avant : 20 en haut, 44 en bas, 56 sur les côtés),
    // et fenêtre centrée dans l'écran (avant : décalée de 20 vers le bas).
    private const float FrameMargin = 44f;
    private const float LeftX = FrameMargin, LeftW = 790f, PageX = FrameMargin + 834f, PageW = 814f, PageTop = -151f, PageH = 800f;

    private void BuildWindow()
    {
        _window = new GameObject("GrimoireWindow", typeof(RectTransform), typeof(CanvasGroup));
        var wrt = (RectTransform)_window.transform;
        wrt.SetParent(_rootCanvas.transform, false);
        Stretch(wrt, 0f);
        _windowGroup = _window.GetComponent<CanvasGroup>();
        // Pas de Canvas propre (overrideSorting) : testé le 2026-11-15, la fenêtre ne s'affichait plus du tout. Dernier enfant
        // du Canvas racine (SetAsLastSibling à chaque ouverture) = au-dessus de tout le menu.

        // voile : assombrit le menu et ferme la fenêtre au clic
        Image dim = NewImage("Dim", wrt, null, new Color(0f, 0f, 0f, 0.66f));
        Stretch(dim.rectTransform, 0f);
        dim.raycastTarget = true;
        var dimBtn = dim.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(() => Close(instant: false));
        ButtonHoverFX.Exclude(dimBtn);

        Image panel = NewImage("Panel", wrt, null, Night);
        panel.raycastTarget = true;   // un clic dans la fenêtre ne la ferme pas
        _panel = panel.rectTransform;
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
        _panel.sizeDelta = WindowSize;
        _panel.anchoredPosition = Vector2.zero;

        // profondeur : halo violet très doux derrière le titre
        Image glowTop = NewImage("GlowTop", _panel, TreeSprites.Glow, new Color(0.45f, 0.32f, 0.85f, 0.22f));
        Place(glowTop.rectTransform, WindowSize.x * 0.5f - 640f, -6f, 1280f, 260f);   // à l'intérieur de la fenêtre (pas de masque)

        // fiche (fond) avant le cadre, pour que le cadre reste au-dessus
        Image page = NewImage("Page", _panel, null, PageBack);
        _page = page.rectTransform;
        Place(_page, PageX, PageTop, PageW, PageH);
        AddBorder(_page, new Color(0.58f, 0.52f, 0.92f, 0.28f), 2f);

        _panel.gameObject.AddComponent<BrassFrameBorder>();   // même cadre laiton que le menu Pause (l'or reste sur le cadre)

        TextMeshProUGUI title = NewText("Title", _panel, TitleFont, 58f, Gold, TextAlignmentOptions.Center);
        Place(title.rectTransform, 0f, -35f, WindowSize.x, 62f);
        title.text = Loc.T("Grimoire");
        _progress = NewText("Progress", _panel, GameFonts.Body, 21f, Lavender, TextAlignmentOptions.Center);
        Place(_progress.rectTransform, 0f, -107f, WindowSize.x, 28f);

        BuildCloseButton();

        // « Tout récupérer » : visible quand au moins deux primes attendent
        _claimAll = MakeClaimButton(_panel, "ClaimAll", Loc.T("Tout récupérer"), 210f, 42f, ClaimAllRewards);
        Place((RectTransform)_claimAll.transform, LeftX, -FrameMargin, 210f, 42f);

        // collection
        var cards = new List<UpgradeData>();
        var fusions = new List<UpgradeData>();
        if (_upgrades != null)
            foreach (UpgradeData u in _upgrades)
            {
                if (u == null) continue;
                if (u.upgradeType == UpgradeType.Fusion) fusions.Add(u); else cards.Add(u);
            }

        // Même écart au-dessus des médailles (filet -> médaille) et en dessous (bas du nom -> filet suivant).
        float y = PageTop;
        y = Section(Loc.T("Cartes"), y);
        y = Row(cards.Count, 96f, LabelOneLine, y, i => UpgradeTile(cards[i]));
        y = Section(Loc.T("Fusions"), NextSection(y));
        y = Row(fusions.Count, 96f, LabelTwoLines, y, i => UpgradeTile(fusions[i]));
        y = Section(Loc.T("Boss"), NextSection(y));
        BossRow(y, PageTop - PageH);

        _window.SetActive(false);
    }

    // Croix de fermeture : même bouton que la fiche d'un nœud de l'arbre (NodeDetailPanel/CloseButton : disque violet sombre,
    // X Bangers lavande), avec la même animation (CloseButtonHover : le disque passe au rouge et le bouton grossit).
    private void BuildCloseButton()
    {
        const float size = 46f;
        var close = new GameObject("Close", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        var crt = (RectTransform)close.transform;
        crt.SetParent(_panel, false);
        crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = new Vector2(-FrameMargin - size * 0.5f, -FrameMargin - size * 0.5f);
        crt.sizeDelta = new Vector2(size, size);
        Image cback = close.GetComponent<Image>();
        cback.sprite = HudSprites.Disc;
        cback.color = new Color(0.082f, 0.067f, 0.122f, 0.95f);
        Image cring = NewImage("Ring", crt, HudSprites.Ring, new Color(0.61f, 0.58f, 0.68f, 0.35f));
        Stretch(cring.rectTransform, 0f);
        TextMeshProUGUI cx = NewText("X", crt, TitleFont, size * 0.65f, new Color(0.612f, 0.576f, 0.682f, 1f), TextAlignmentOptions.Center);
        Stretch(cx.rectTransform, 0f);
        cx.text = "X";
        var btn = close.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;   // la couleur est animée par CloseButtonHover
        btn.onClick.AddListener(() => Close(instant: false));
        close.AddComponent<CloseButtonHover>();       // lit la couleur de repos du disque et de la croix à son Awake
    }

    // AJOUTÉ (2026-11-22, retour utilisateur : « mets de la ponctuation dans les descriptions, des points en fin de phrase ») -
    // les textes des cartes s'écrivent sans point final ailleurs dans le jeu (typographie des cartes) ; dans la fiche du Grimoire,
    // ce sont des phrases : on ajoute le point s'il manque (point idéographique en chinois et en japonais).
    private static string Sentence(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        s = s.TrimEnd();
        char last = s[s.Length - 1];
        if (".!?…。！？．".IndexOf(last) >= 0) return s;
        bool cjk = Loc.Current == GameLanguage.ChineseSimplified || Loc.Current == GameLanguage.Japanese;
        return s + (cjk ? "。" : ".");
    }

    // ---- collection (colonne de gauche) -----------------------------------------------------------------------------------
    private Tile UpgradeTile(UpgradeData u)
    {
        bool fusion = u.upgradeType == UpgradeType.Fusion;
        return new Tile
        {
            id = Grimoire.UpgradeId(u),
            name = u.Name,
            sprite = u.icon,
            upgrade = u,
            tint = BranchTint(u.Branch),
            eclats = Grimoire.UpgradeEclats(u),
            hint = Sentence(fusion ? Loc.T("Obtenez cette fusion une première fois pour la découvrir")
                                   : Loc.T("Choisissez cette carte une première fois pour la découvrir")),
        };
    }

    private Tile BossTile(int i) => new Tile
    {
        id = Grimoire.BossId(i + 1),
        name = Loc.T(i < _bossNames.Length ? _bossNames[i] : "Boss"),
        sprite = _bossPortraits != null && i < _bossPortraits.Length ? _bossPortraits[i] : null,
        boss = i,
        tint = BossTints[i],
        eclats = Grimoire.BossEclats,
        hint = Sentence(Loc.T("Battez ce boss une première fois pour le découvrir")),
    };

    private static Color BranchTint(UpgradeBranch b)
    {
        switch (b)
        {
            case UpgradeBranch.Aether: return new Color(0.95f, 0.36f, 0.22f);
            case UpgradeBranch.Kael: return new Color(0.20f, 0.80f, 0.48f);
            case UpgradeBranch.Lyra: return new Color(0.36f, 0.50f, 1f);
            default: return new Color(0.55f, 0.42f, 1f);
        }
    }

    // Écart entre le filet d'une rubrique et ce qu'il sépare, identique au-dessus et en dessous.
    private const float SectionGap = 26f, RuleMid = 16f;   // RuleMid : du haut du titre au milieu du filet
    private const float LabelOneLine = 19f, LabelTwoLines = 37f, LabelDrop = 10f;   // hauteur réelle des noms, écart médaille -> nom
    private float Section(string label, float y) { SectionIn(_panel, label, LeftX, y, LeftW, 28f); return y - RuleMid - SectionGap; }
    private static float NextSection(float labelBottom) => labelBottom - SectionGap + RuleMid;

    // Titre de rubrique suivi d'un filet sur la même ligne (pas de ligne vide entre le titre et son contenu).
    private float SectionIn(RectTransform parent, string label, float x, float y, float width, float size)
    {
        TextMeshProUGUI t = NewText("Section", parent, TitleFont, size, Lavender, TextAlignmentOptions.MidlineLeft);
        Place(t.rectTransform, x, y, width, size + 4f);
        t.text = label;
        float used = t.GetPreferredValues(label).x + 14f;
        Image rule = NewImage("Rule", parent, OrnamentSprites.Rule(fadeEnds: true), new Color(0.58f, 0.52f, 0.92f, 0.42f));
        Place(rule.rectTransform, x + used, y - size * 0.5f + 1f, width - used, 5f);
        return y - size - 4f;
    }

    // marge de l'icône dans son cadre rond, par côté (2026-11-22, retour utilisateur : certaines icônes dépassaient du cadre ;
    // 0,1 -> 0,17 : l'icône occupe 66 % du cadre au lieu de 80 %)
    private const float IconInset = 0.17f;
    private const int PerRow = 6;

    // Vignettes par rangées de 6 (la dernière rangée est centrée) : médaille, puis nom dessous.
    private float Row(int n, float s, float labelH, float y, System.Func<int, Tile> make)
    {
        const float pitch = LeftW / PerRow;
        float rowH = s + LabelDrop + labelH + 18f;
        float lastH = 0f;   // hauteur réelle des noms de la dernière rangée (une ou deux lignes selon la langue)
        int lastRow = (n - 1) / PerRow;
        for (int i = 0; i < n; i++)
        {
            int row = i / PerRow, inRow = Mathf.Min(PerRow, n - row * PerRow);
            float x = LeftX + (LeftW - inRow * pitch) * 0.5f + (i - row * PerRow) * pitch;
            Tile tile = make(i);
            RectTransform cell = NewCell(x, y - row * rowH, pitch, s + LabelDrop + labelH);

            tile.frame = NewImage("Frame", cell, HudSprites.Disc, NightRaised);
            Place(tile.frame.rectTransform, (pitch - s) * 0.5f, 0f, s, s);
            tile.halo = NewImage("Halo", tile.frame.rectTransform, HudSprites.RingFlat, Color.clear);
            Stretch(tile.halo.rectTransform, -7f);
            Image ring = NewImage("Ring", tile.frame.rectTransform, HudSprites.RingFlat, Color.white);
            Stretch(ring.rectTransform, -2f);
            tile.ring = new[] { ring };
            tile.icon = NewImage("Icon", tile.frame.rectTransform, tile.sprite, Color.white);
            Stretch(tile.icon.rectTransform, s * IconInset);

            tile.label = NewText("Name", cell, GameFonts.Body, labelH > 30f ? 16.5f : 15.5f, TextColor, TextAlignmentOptions.Top);
            Place(tile.label.rectTransform, 5f, -s - LabelDrop, pitch - 10f, labelH);
            if (labelH > 30f) { tile.label.textWrappingMode = TextWrappingModes.Normal; tile.label.lineSpacing = -12f; }
            tile.label.overflowMode = TextOverflowModes.Overflow;
            // deux lignes seulement si le nom peut être coupé et ne tient pas sur une (un mot seul est rétréci, pas coupé)
            bool breakable = tile.name.Trim().Contains(" ") || System.Linq.Enumerable.Any(tile.name, c => c >= 0x2E80);   // chinois/japonais : coupure entre caractères
            bool twoLines = labelH > 30f && breakable && tile.label.GetPreferredValues(tile.name).x > pitch - 10f;
            if (row == lastRow) lastH = Mathf.Max(lastH, twoLines ? LabelTwoLines : tile.label.GetPreferredValues(tile.name).y);   // une ligne : hauteur réelle (les polices CJK descendent plus bas)
            FinishTile(tile, new Vector2(s * 0.5f - 13f, s * 0.5f - 13f));
        }
        int rows = Mathf.CeilToInt(n / (float)PerRow);
        return y - (rows - 1) * rowH - s - LabelDrop - Mathf.Min(labelH, lastH);   // bas des noms de la dernière rangée
    }

    // Boss : trois tableaux larges, sur toute la largeur et jusqu'au bas de la colonne.
    private void BossRow(float y, float bottom)
    {
        const float gap = 22f, labelH = 30f;
        float w = (LeftW - gap * 2f) / 3f, h = y - bottom - labelH - 4f;
        for (int i = 0; i < 3; i++)
        {
            Tile tile = BossTile(i);
            RectTransform cell = NewCell(LeftX + i * (w + gap), y, w, h + labelH + 4f);
            tile.frame = NewImage("Frame", cell, null, NightRaised);
            Place(tile.frame.rectTransform, 0f, 0f, w, h);
            tile.halo = NewImage("Halo", tile.frame.rectTransform, TreeSprites.Glow, Color.clear);
            Stretch(tile.halo.rectTransform, 2f);
            tile.icon = NewImage("Icon", tile.frame.rectTransform, tile.sprite, Color.white);
            Stretch(tile.icon.rectTransform, 12f);
            tile.ring = AddBorder(tile.frame.rectTransform, Color.white, 2f);
            tile.label = NewText("Name", cell, GameFonts.Body, 18f, TextColor, TextAlignmentOptions.Center);
            Place(tile.label.rectTransform, 0f, -h - 4f, w, labelH);
            FinishTile(tile, new Vector2(w * 0.5f - 18f, h * 0.5f - 18f));
        }
    }

    private RectTransform NewCell(float x, float y, float w, float h)
    {
        var cell = new GameObject("Entry", typeof(RectTransform)).GetComponent<RectTransform>();
        cell.SetParent(_panel, false);
        Place(cell, x, y, w, h);
        return cell;
    }

    // Partie commune des vignettes : le cadre est le bouton (2026-12-12 : seule la médaille est cliquable ; le grossissement au
    // survol vient de ButtonHoverFX), point bleu quand une prime attend.
    private void FinishTile(Tile tile, Vector2 dotPos)
    {
        // pivot au centre (position inchangée) : le grossissement au survol part du milieu, il ne décale pas la vignette
        RectTransform f = tile.frame.rectTransform;
        Vector2 size = f.sizeDelta;
        f.pivot = new Vector2(0.5f, 0.5f);
        f.anchoredPosition += new Vector2(size.x * 0.5f, -size.y * 0.5f);
        var btn = tile.frame.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = tile.frame;
        tile.frame.raycastTarget = true;   // NewImage les désactive toutes : sans ça, plus aucun clic
        btn.onClick.AddListener(() => Select(tile));
        tile.icon.preserveAspect = true;
        float max = tile.label.fontSize;
        tile.label.enableAutoSizing = true; tile.label.fontSizeMax = max; tile.label.fontSizeMin = 11f;

        Image dot = NewImage("Reward", f, HudSprites.Disc, ClaimBlue);
        dot.rectTransform.anchoredPosition = dotPos;
        dot.rectTransform.sizeDelta = new Vector2(26f, 26f);
        Image dotRing = NewImage("Ring", dot.rectTransform, HudSprites.Ring, new Color(1f, 1f, 1f, 0.9f));
        Stretch(dotRing.rectTransform, 0f);
        if (_eclatIcon != null)
        {
            Image ic = NewImage("Eclat", dot.rectTransform, _eclatIcon, Color.white);
            ic.preserveAspect = true;
            Stretch(ic.rectTransform, 5f);
        }
        tile.dot = dot.gameObject;
        _tiles.Add(tile);
    }

    // Filet fin sur les quatre bords d'un rectangle (bas, haut, gauche, droite).
    private static Image[] AddBorder(RectTransform rt, Color color, float thick)
    {
        var from = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
        var to = new[] { new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        var edges = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            edges[i] = NewImage("Edge", rt, null, color);
            RectTransform r = edges[i].rectTransform;
            r.anchorMin = from[i];
            r.anchorMax = to[i];
            r.pivot = from[i];
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = i < 2 ? new Vector2(0f, thick) : new Vector2(thick, 0f);
        }
        return edges;
    }

    private GameObject MakeClaimButton(RectTransform parent, string name, string text, float width, float height, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(width, height);
        Image back = go.GetComponent<Image>();
        back.sprite = HudSprites.Pill;
        back.type = Image.Type.Sliced;
        back.color = ClaimBlue;
        TextMeshProUGUI label = NewText("Label", rt, TitleFont, 25f, Color.white, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 0f);
        label.margin = new Vector4(12f, 0f, 12f, 0f);
        label.enableAutoSizing = true; label.fontSizeMax = 25f; label.fontSizeMin = 13f;
        label.text = text;
        var btn = go.GetComponent<Button>();
        var cb = btn.colors;
        cb.normalColor = Color.white; cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f); cb.pressedColor = new Color(0.82f, 0.82f, 0.9f, 1f);
        cb.selectedColor = Color.white; cb.colorMultiplier = 1.25f; cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(action);
        return go;
    }

    // ---- récupération d'une prime -----------------------------------------------------------------------------------------
    private void Claim(Tile tile)
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (meta == null || !meta.ClaimDiscovery(tile.id, tile.eclats)) return;
        _badgeCheck = 0f;
        Refresh();
        if (_shown == tile) FillPage(tile);
        StartCoroutine(ClaimFX(tile));
    }

    private void ClaimAllRewards()
    {
        foreach (Tile t in _tiles)
            if (t.discovered && !t.claimed) Claim(t);
    }

    // « +50 » et l'icône d'éclat montent depuis l'entrée en s'effaçant ; l'icône de l'entrée fait un petit bond.
    private IEnumerator ClaimFX(Tile tile)
    {
        var go = new GameObject("ClaimFX", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_panel, false);
        RectTransform frame = tile.frame.rectTransform;
        Vector2 start = (Vector2)_panel.InverseTransformPoint(frame.TransformPoint(frame.rect.center));
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(220f, 48f);
        var group = go.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        TextMeshProUGUI amount = NewText("Amount", rt, TitleFont, 40f, EclatText, TextAlignmentOptions.Center);
        Stretch(amount.rectTransform, 0f);
        amount.outlineWidth = 0.2f;
        amount.outlineColor = new Color32(10, 14, 40, 255);
        amount.text = "+" + tile.eclats;
        if (_eclatIcon != null)
        {
            Image ic = NewImage("Eclat", rt, _eclatIcon, Color.white);
            ic.preserveAspect = true;
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            ic.rectTransform.sizeDelta = new Vector2(34f, 34f);
            ic.rectTransform.anchoredPosition = new Vector2(amount.GetPreferredValues(amount.text).x * 0.5f + 22f, 2f);
        }

        const float duration = 1.1f;
        float t = 0f;
        while (t < duration && go != null && _panel != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            rt.anchoredPosition = start + new Vector2(0f, 20f + 70f * (1f - (1f - k) * (1f - k)));
            group.alpha = k < 0.15f ? k / 0.15f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.5f) / 0.5f);
            float pop = k < 0.25f ? Mathf.Sin(k / 0.25f * Mathf.PI) * 0.18f : 0f;   // bond de l'icône
            frame.localScale = new Vector3(1f + pop, 1f + pop, 1f);
            yield return null;
        }
        if (frame != null) frame.localScale = Vector3.one;
        if (go != null) Destroy(go);
    }

    // Les entrées dont la prime attend : cadre bleu qui respire.
    private void PulseClaimable()
    {
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
        Color c = Color.Lerp(new Color(0.40f, 0.68f, 1f, 0.55f), new Color(0.62f, 0.86f, 1f, 1f), k);
        foreach (Tile t in _tiles)
            if (t.discovered && !t.claimed && t != _shown) SetRing(t, c);
    }

    private static void SetRing(Tile t, Color c) { foreach (Image e in t.ring) e.color = c; }

    // ---- fiche (colonne de droite) ----------------------------------------------------------------------------------------
    // REFONTE (2026-12-20, retour utilisateur : descriptions pas professionnelles, ton à revoir, trop d'effets de vide) - d'après
    // les bestiaires de Monster Hunter (une note sur la créature, puis ses attaques, puis un conseil pratique, sans mélanger) et
    // de Vampire Survivors (données courtes, toujours les mêmes rubriques dans le même ordre). La fiche ne s'ouvre plus par-dessus
    // la collection : elle occupe la moitié droite, toujours remplie par l'entrée choisie. L'illustration prend toute la hauteur
    // laissée libre par le texte : une fiche courte a une grande image, une fiche longue une plus petite, jamais de trou.
    private const float Pad = 40f, FooterH = 80f, ArtMin = 100f, ArtMax = 540f;
    private RectTransform _content;
    private CanvasGroup _contentGroup;
    private float _contentAlpha;

    private void Select(Tile tile)
    {
        if (tile == null || _shown == tile) return;
        _shown = tile;
        RefreshRings();
        _contentAlpha = 0f;
        FillPage(tile);
    }

    private void TickPage()
    {
        if (_contentGroup == null || _contentAlpha >= 1f) return;
        _contentAlpha = Mathf.MoveTowards(_contentAlpha, 1f, Time.unscaledDeltaTime / 0.16f);
        _contentGroup.alpha = _contentAlpha;
    }

    private void FillPage(Tile tile)
    {
        if (_content != null) { _content.gameObject.SetActive(false); Destroy(_content.gameObject); }
        var go = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
        _content = (RectTransform)go.transform;
        _content.SetParent(_page, false);
        Stretch(_content, 0f);
        _contentGroup = go.GetComponent<CanvasGroup>();
        _contentGroup.alpha = _contentAlpha;

        // le texte d'abord (sa hauteur décide de celle de l'illustration)
        var body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
        body.SetParent(_content, false);
        Place(body, Pad, 0f, PageW - Pad * 2f, 10f);
        float textH = -FillBody(tile, body);
        float free = PageH - FooterH - textH - 22f;
        float art = Mathf.Clamp(free, ArtMin, ArtMax);
        body.anchoredPosition = new Vector2(Pad, -art - 22f - Mathf.Max(0f, free - art) * 0.35f);

        FillArt(tile, art);
        FillFooter(tile);
    }

    private void FillArt(Tile tile, float height)
    {
        bool found = tile.discovered;
        Image back = NewImage("Art", _content, null, PageDark);
        Place(back.rectTransform, 2f, -2f, PageW - 4f, height - 2f);
        back.gameObject.AddComponent<RectMask2D>();   // le halo déborde de l'image : coupé net au bord
        Color tint = found ? tile.tint : new Color(0.35f, 0.33f, 0.5f);
        Image glow = NewImage("Glow", back.rectTransform, TreeSprites.Glow, new Color(tint.r, tint.g, tint.b, found ? 0.50f : 0.22f));
        glow.rectTransform.sizeDelta = new Vector2(PageW * 1.15f, height * 1.7f);
        if (tile.sprite != null)
        {
            Image icon = NewImage("Picture", back.rectTransform, tile.sprite, found ? Color.white : Locked);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, tile.boss >= 0 ? 12f : 22f);
        }
        Image rule = NewImage("Rule", _content, OrnamentSprites.Rule(fadeEnds: false), new Color(0.58f, 0.52f, 0.92f, 0.45f));
        Place(rule.rectTransform, 0f, -height + 2f, PageW, 5f);
    }

    // Écrit la fiche de haut en bas dans « body » ; renvoie la position du bas (négative).
    private float FillBody(Tile tile, RectTransform body)
    {
        float w = PageW - Pad * 2f;
        bool found = tile.discovered;
        TextMeshProUGUI name = NewText("Name", body, TitleFont, 42f, found ? Gold : Muted, TextAlignmentOptions.MidlineLeft);
        Place(name.rectTransform, 0f, 0f, w, 46f);
        name.enableAutoSizing = true; name.fontSizeMax = 42f; name.fontSizeMin = 24f;
        name.text = found ? tile.name : "???";
        float y = -54f;
        y = Paragraph(body, Category(tile), 19f, Lavender, 0f, y, w) - 14f;
        if (!found) return Paragraph(body, tile.hint, 21f, TextColor, 0f, y, w) - 14f;
        if (tile.boss >= 0) return FillBoss(tile.boss, body, y, w);
        return tile.upgrade.upgradeType == UpgradeType.Fusion ? FillFusion(tile.upgrade, body, y, w) : FillCard(tile.upgrade, body, y, w);
    }

    private static string Category(Tile tile)
    {
        const string dot = "  ·  ";
        if (tile.boss >= 0)
        {
            string arrival = Loc.F("Apparaît à {0} en mode Classique", BossTimes[tile.boss]);
            return tile.discovered ? Loc.T(BossRoles[tile.boss]) + dot + arrival : arrival;
        }
        UpgradeBranch b = tile.upgrade.Branch;
        string hero = b == UpgradeBranch.Universal ? Loc.T("Tous les héros") : b.ToString();   // noms des héros : identiques partout
        if (tile.upgrade.upgradeType == UpgradeType.Fusion) return Loc.T("Fusion") + dot + hero;
        return (b == UpgradeBranch.Universal ? Loc.T("Carte") : Loc.T("Sort exclusif")) + dot + hero;
    }

    private float FillBoss(int i, RectTransform body, float y, float w)
    {
        y = Paragraph(body, Loc.T(BossLore[i]), 21f, TextColor, 0f, y, w) - 20f;
        y = SectionIn(body, Loc.T("Attaques"), 0f, y, w, 24f) - 10f;
        string[] a = BossAttacks[i];
        var rows = new List<KeyValuePair<string, string>>();
        for (int k = 0; k + 1 < a.Length; k += 2) rows.Add(new KeyValuePair<string, string>(Loc.T(a[k]), Loc.T(a[k + 1])));
        y = Table(body, rows, y, w) - 12f;

        // conseil : encadré, filet lavande à gauche
        Image box = NewImage("Tip", body, null, NightRaised);
        Image bar = NewImage("Bar", box.rectTransform, null, Lavender);
        string head = "<color=#" + ColorUtility.ToHtmlStringRGB(Lavender) + "><b>" + Loc.T("Conseil") + "</b></color>   ";
        float bottom = Paragraph(body, head + Loc.T(BossTip[i]), 19f, TextColor, 22f, y - 13f, w - 40f) - 13f;
        Place(box.rectTransform, 0f, y, w, y - bottom);
        Place(bar.rectTransform, 0f, 0f, 4f, y - bottom);
        return bottom - 14f;
    }

    private float FillCard(UpgradeData u, RectTransform body, float y, float w)
    {
        if (u.IsStackingBonus)
        {
            y = Paragraph(body, Sentence(u.StackingEffect), 21f, TextColor, 0f, y, w) - 10f;
            return Paragraph(body, Loc.F("{0} niveaux, l'effet se cumule à chaque prise.", u.MaxLevel), 19f, Muted, 0f, y, w) - 14f;
        }
        y = Paragraph(body, Sentence(u.Description), 21f, TextColor, 0f, y, w) - 20f;
        y = SectionIn(body, Loc.T("Niveaux"), 0f, y, w, 24f) - 10f;
        var rows = new List<KeyValuePair<string, string>>();
        foreach (KeyValuePair<string, string> l in u.LevelList()) rows.Add(new KeyValuePair<string, string>(l.Key, Sentence(l.Value)));
        y = Table(body, rows, y, w) - 12f;

        // fusions possibles : icône et nom de la fusion (masqués tant qu'elle n'est pas découverte), avec quelle carte
        var mine = new List<UpgradeData>();
        foreach (UpgradeData f in _upgrades)
            if (f != null && f.upgradeType == UpgradeType.Fusion && (f.FusionSource1 == u.upgradeType || f.FusionSource2 == u.upgradeType)) mine.Add(f);
        if (mine.Count == 0) return y - 8f;
        y = SectionIn(body, Loc.T("Fusions"), 0f, y, w, 24f) - 12f;
        foreach (UpgradeData f in mine)
        {
            bool known = Grimoire.IsDiscovered(Data, Grimoire.UpgradeId(f));
            UpgradeData partner = FindCard(f.FusionSource1 == u.upgradeType ? f.FusionSource2 : f.FusionSource1);
            Medal(body, f.icon, 0f, y, 44f, known);
            TextMeshProUGUI t = NewText("Fusion", body, GameFonts.Body, 18f, TextColor, TextAlignmentOptions.MidlineLeft);
            Place(t.rectTransform, 58f, y, w - 58f, 44f);
            t.enableAutoSizing = true; t.fontSizeMax = 18f; t.fontSizeMin = 12f;
            t.text = "<color=#" + ColorUtility.ToHtmlStringRGB(known ? Gold : Muted) + "><b>" + (known ? f.Name : "???") + "</b></color>   "
                     + (partner != null ? "+  " + partner.Name : "");
            y -= 54f;
        }
        return y - 8f;
    }

    private float FillFusion(UpgradeData u, RectTransform body, float y, float w)
    {
        y = Paragraph(body, Sentence(u.Description), 21f, TextColor, 0f, y, w) - 20f;
        y = SectionIn(body, Loc.T("Combinaison"), 0f, y, w, 24f) - 14f;
        const float s = 84f, col = 220f;
        UpgradeData[] src = { FindCard(u.FusionSource1), FindCard(u.FusionSource2) };
        float x0 = w * 0.5f - col - 20f;
        for (int i = 0; i < 2; i++)
        {
            if (src[i] == null) continue;
            float x = x0 + i * (col + 40f);
            Medal(body, src[i].icon, x + (col - s) * 0.5f, y, s, true);
            TextMeshProUGUI t = NewText("Source", body, GameFonts.Body, 19f, TextColor, TextAlignmentOptions.Center);
            Place(t.rectTransform, x, y - s - 4f, col, 28f);
            t.enableAutoSizing = true; t.fontSizeMax = 19f; t.fontSizeMin = 12f;
            t.text = src[i].Name;
        }
        TextMeshProUGUI plus = NewText("Plus", body, TitleFont, 46f, Gold, TextAlignmentOptions.Center);
        Place(plus.rectTransform, w * 0.5f - 30f, y - 14f, 60f, 56f);
        plus.text = "+";
        y -= s + 46f;
        TextMeshProUGUI need = NewText("Condition", body, GameFonts.Body, 18f, Muted, TextAlignmentOptions.Center);
        Place(need.rectTransform, 0f, y, w, 26f);
        need.enableAutoSizing = true; need.fontSizeMax = 18f; need.fontSizeMin = 12f;
        need.text = Loc.T("Les deux cartes doivent être au niveau maximum.");
        return y - 26f - 14f;
    }

    private UpgradeData FindCard(UpgradeType type)
    {
        foreach (UpgradeData u in _upgrades) if (u != null && u.upgradeType == type) return u;
        return null;
    }

    private static void Medal(RectTransform parent, Sprite sprite, float x, float y, float s, bool known)
    {
        Image disc = NewImage("Medal", parent, HudSprites.Disc, NightRaised);
        Place(disc.rectTransform, x, y, s, s);
        Image ring = NewImage("Ring", disc.rectTransform, HudSprites.RingFlat, new Color(0.58f, 0.52f, 0.92f, 0.5f));
        Stretch(ring.rectTransform, -1f);
        Image icon = NewImage("Icon", disc.rectTransform, sprite, known ? Color.white : Locked);
        Stretch(icon.rectTransform, s * IconInset);
        icon.preserveAspect = true;
    }

    // Tableau à deux colonnes : intitulé en or, texte à droite. La 1re colonne s'adapte à l'intitulé le plus long.
    private static float Table(RectTransform body, List<KeyValuePair<string, string>> rows, float y, float w)
    {
        const float size = 19.5f;
        float col = 60f;
        var heads = new List<TextMeshProUGUI>();
        foreach (KeyValuePair<string, string> r in rows)
        {
            TextMeshProUGUI head = NewText("Head", body, GameFonts.Body, size, Gold, TextAlignmentOptions.TopLeft);
            head.fontStyle = FontStyles.Bold;
            head.text = r.Key;
            col = Mathf.Max(col, head.GetPreferredValues(r.Key).x + 2f);
            heads.Add(head);
        }
        col = Mathf.Min(col, w * 0.34f) + 18f;
        for (int i = 0; i < rows.Count; i++)
        {
            Place(heads[i].rectTransform, 0f, y, col - 12f, 28f);
            heads[i].enableAutoSizing = true; heads[i].fontSizeMax = size; heads[i].fontSizeMin = 11f;
            y = Paragraph(body, rows[i].Value, size, TextColor, col, y, w - col) - 9f;
        }
        return y;
    }

    private static float Paragraph(RectTransform parent, string text, float size, Color color, float x, float y, float w)
    {
        TextMeshProUGUI t = NewText("Text", parent, GameFonts.Body, size, color, TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.text = text;
        float h = Mathf.Ceil(t.GetPreferredValues(text, w, 0f).y);
        Place(t.rectTransform, x, y, w, h);
        return y - h;
    }

    // Bas de la fiche : la prime, et le bouton pour la récupérer (ou l'état).
    private void FillFooter(Tile tile)
    {
        Image back = NewImage("Footer", _content, null, PageDark);
        Place(back.rectTransform, 2f, -PageH + FooterH, PageW - 4f, FooterH - 2f);
        RectTransform f = back.rectTransform;
        TextMeshProUGUI label = NewText("RewardLabel", f, GameFonts.Body, 19f, Muted, TextAlignmentOptions.MidlineLeft);
        Place(label.rectTransform, Pad, -19f, 220f, 40f);
        label.text = Loc.T("Récompense");
        float x = Pad + label.GetPreferredValues(label.text).x + 16f;
        if (_eclatIcon != null)
        {
            Image ic = NewImage("Eclat", f, _eclatIcon, Color.white);
            ic.preserveAspect = true;
            Place(ic.rectTransform, x, -22f, 34f, 34f);
            x += 38f;
        }
        TextMeshProUGUI amount = NewText("Reward", f, TitleFont, 32f, tile.claimed ? Muted : EclatText, TextAlignmentOptions.MidlineLeft);
        Place(amount.rectTransform, x, -19f, 160f, 40f);
        amount.text = "+" + tile.eclats;

        if (tile.discovered && !tile.claimed)
        {
            GameObject b = MakeClaimButton(f, "Claim", Loc.T("Récupérer"), 200f, 44f, () => Claim(tile));
            Place((RectTransform)b.transform, PageW - Pad - 204f, -17f, 200f, 44f);
            return;
        }
        TextMeshProUGUI status = NewText("Status", f, GameFonts.Body, 19f, Muted, TextAlignmentOptions.MidlineRight);
        Place(status.rectTransform, PageW - Pad - 304f, -19f, 300f, 40f);
        status.fontStyle = FontStyles.Bold;
        status.text = tile.discovered ? Loc.T("Récupérée") : Loc.T("À découvrir");
    }

    private static SaveData Data => MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.Data : null;

    private void Refresh()
    {
        SaveData data = Data;
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        int found = 0, eclats = 0, waiting = 0;
        foreach (Tile t in _tiles)
        {
            t.discovered = Grimoire.IsDiscovered(data, t.id);
            t.claimed = t.discovered && meta != null && meta.IsDiscoveryClaimed(t.id);
            if (t.discovered) found++;
            if (t.claimed) eclats += t.eclats;
            if (t.discovered && !t.claimed) waiting++;
            t.icon.enabled = t.sprite != null;
            t.icon.color = t.discovered ? Color.white : Locked;   // silhouette sombre tant qu'elle n'est pas découverte
            t.label.text = t.discovered ? t.name : "???";
            t.label.color = t.discovered ? TextColor : Muted;
            t.frame.color = t.discovered ? NightRaised : new Color(0.085f, 0.078f, 0.15f, 1f);
            t.dot.SetActive(t.discovered && !t.claimed);
        }
        RefreshRings();
        _claimAll.SetActive(waiting >= 2);
        _progress.text = Loc.F("{0} / {1} découvertes", found, _tiles.Count) + "   ·   "
                         + Loc.F("{0} éclats gagnés", eclats);
    }

    // Entrée choisie : cadre doré et halo ; les autres : violet discret.
    private void RefreshRings()
    {
        foreach (Tile t in _tiles)
        {
            bool on = t == _shown;
            SetRing(t, on ? Gold : new Color(0.58f, 0.52f, 0.92f, t.discovered ? 0.45f : 0.18f));
            if (t.boss >= 0) t.halo.color = new Color(t.tint.r, t.tint.g, t.tint.b, !t.discovered ? 0.08f : on ? 0.55f : 0.28f);
            else t.halo.color = new Color(Gold.r, Gold.g, Gold.b, on ? 0.35f : 0f);
        }
    }

    // À l'ouverture : la première prime qui attend, sinon la dernière entrée lue, sinon la première découverte.
    private Tile EntryToOpen()
    {
        foreach (Tile t in _tiles) if (t.discovered && !t.claimed) return t;
        if (_shown != null) return _shown;
        foreach (Tile t in _tiles) if (t.discovered) return t;
        return _tiles.Count > 0 ? _tiles[0] : null;
    }

    // ---- utilitaires -----------------------------------------------------------------------------------------------------
    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image img = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) { t.font = font; t.fontSharedMaterial = font.material; }
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        // CORRIGÉ (2026-11-18) - « Ellipsis » supprimait TOUT le texte en japonais / chinois / coréen : la ligne de ces polices est
        // plus haute que le cadre (titre 58 px dans 66, rubrique 28 dans 34), TMP jugeait qu'aucune ligne ne tenait et n'écrivait
        // rien (titre, compteur et rubriques du Grimoire absents). Les cadres sont assez larges : le texte déborde seulement en hauteur.
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // Place un élément par son coin haut-gauche (x vers la droite, y vers le bas en négatif) dans son parent.
    private static void Place(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    // Livre fermé vu de face, dessiné en code : couverture, dos à gauche, tranche des pages à droite, losange au centre.
    private static Sprite _book;
    private static Sprite BookSprite
    {
        get
        {
            if (_book != null) return _book;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float a = 0f, shade = 1f;
                    bool cover = u > 0.20f && u < 0.78f && v > 0.12f && v < 0.88f;
                    bool spine = u > 0.15f && u <= 0.24f && v > 0.10f && v < 0.90f;
                    bool pages = u >= 0.78f && u < 0.84f && v > 0.16f && v < 0.84f;
                    if (cover) { a = 1f; shade = 0.95f; }
                    if (spine) { a = 1f; shade = 0.75f; }
                    if (pages) { a = 1f; shade = (Mathf.Repeat(v * 40f, 1f) < 0.5f) ? 0.85f : 0.6f; }
                    // losange gravé au centre de la couverture
                    float du = Mathf.Abs(u - 0.49f) / 0.12f, dv = Mathf.Abs(v - 0.5f) / 0.16f;
                    if (cover && du + dv < 1f) shade = du + dv > 0.72f ? 0.45f : 0.95f;
                    // filets de la couverture
                    if (cover && (Mathf.Abs(v - 0.2f) < 0.012f || Mathf.Abs(v - 0.8f) < 0.012f)) shade = 0.5f;
                    px[y * n + x] = new Color(shade, shade, shade, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            _book = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _book;
        }
    }
}
