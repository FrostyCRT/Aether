using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTE (2026-09-19) - fiche de détail d'une compétence (remplace l'ancien encart brun
// Liberation Sans : titre + paragraphe + 3 lignes qui se chevauchaient + boutons Unity par
// défaut). Même langage que la fiche Personnage : fond nuit, filet et barre à la couleur du
// personnage, médaillon d'en-tête, puces d'information, séparateurs, Bangers partout.
//
// Lecture de haut en bas :
//   1. QUI      - médaillon + nom + puces (personnage · niveau ou talent unique) ;
//   2. QUOI     - description (texte du jeu, SkillTreeData) ;
//   3. PALIERS  - 3 lignes (acquis / prochain / à venir) avec l'effet ET le prix de chacun
//                 -> on voit toute la progression, pas seulement le prochain cran ;
//   4. REQUIS   - prérequis avec leur état (rempli / manquant), lus dans SkillTreeData ;
//   5. ACHAT    - coût, or actuel, or restant après achat, raison exacte d'un blocage.
//
// Ce composant ne construit rien (la hiérarchie est dans la scène, faite par
// SkillTreePageBuilder) : il lit MetaProgressionManager / SkillTreeData et remplit les champs.
// Il ne modifie jamais la sauvegarde : l'achat reste dans SkillTreeUI.OnBuyClicked.
public class SkillDetailPanel : MonoBehaviour
{
    [System.Serializable]
    public class AccentTarget
    {
        public Graphic graphic;
        [Range(0f, 1f)] public float alpha = 1f;
    }

    [System.Serializable]
    public class Chip
    {
        public RectTransform root;
        public Image border;
        public Image fill;
        public TextMeshProUGUI label;
    }

    [System.Serializable]
    public class LevelRow
    {
        public GameObject root;
        public Image highlight;
        public Image pipRing;
        public Image pipFill;
        public TextMeshProUGUI tag;
        public TextMeshProUGUI effect;
        public TextMeshProUGUI right;
        public Image coin;
    }

    [System.Serializable]
    public class PrereqRow
    {
        public GameObject root;
        public Image pipRing;
        public Image pipFill;
        public TextMeshProUGUI text;
    }

    [Header("Couleur du personnage")]
    [SerializeField] private AccentTarget[] _accentTargets;

    [System.Serializable]
    public class IconScale
    {
        public string nodeId;
        [Range(0.3f, 1.2f)] public float scale = 1f;
    }

    [Header("En-tête")]
    [SerializeField] private Image _ring;
    [SerializeField] private Image _icon;
    [Tooltip("Correction de taille par icône (1 = taille normale dans le cadre). Une icône dont le dessin est plus grand que les autres est réduite ici, sans toucher aux autres.")]
    [SerializeField] private IconScale[] _iconScales = { new IconScale { nodeId = "concentration", scale = 0.8f } };
    [SerializeField] private TextMeshProUGUI _name;
    [SerializeField] private Chip _chipOwner;
    [SerializeField] private Chip _chipKind;

    [Header("Description")]
    [SerializeField] private TextMeshProUGUI _description;

    [Header("Paliers")]
    [SerializeField] private GameObject _levelsGroup;
    [SerializeField] private LevelRow[] _levels;

    [Header("Prérequis")]
    [SerializeField] private GameObject _prereqGroup;
    [SerializeField] private PrereqRow[] _prereqs;

    [Header("Achat")]
    [SerializeField] private TextMeshProUGUI _costLabel;
    [SerializeField] private TextMeshProUGUI _costValue;
    [SerializeField] private Image _costCoin;
    [SerializeField] private TextMeshProUGUI _goldValue;
    [SerializeField] private TextMeshProUGUI _afterValue;
    [SerializeField] private TextMeshProUGUI _statusText;
    [SerializeField] private Button _buyButton;
    [SerializeField] private Image _buyImage;
    [SerializeField] private TextMeshProUGUI _buyLabel;
    [SerializeField] private Button _closeButton;

    // (2026-12-24) couleurs du texte du bouton d'achat : voir ParchmentLabel (rendu commun des boutons parchemin)
    private bool _buyLabelPrepared;

    public Button BuyButton => _buyButton;
    public Button CloseButton => _closeButton;

    // Remplit la fiche pour un nœud. Retourne rien : SkillTreeUI relit l'état du manager
    // lui-même quand il en a besoin.
    public void Populate(string nodeId, Sprite icon)
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        SkillTreeData.NodeData data = SkillTreeData.Get(nodeId);
        if (meta == null || data == null) return;

        Color accent = SkillTreeStyle.Accent(data.branch);
        string owner = SkillTreeStyle.CharacterName(data.branch);
        bool unique = data.isUnique;
        int max = SkillTreeStyle.MaxLevel(data);
        int level = SkillTreeStyle.CurrentLevel(nodeId);
        int gold = meta.Data.totalGold;
        int cost = meta.GetNodeCost(nodeId);            // -1 : plus rien à acheter
        bool maxed = level >= max;
        bool unlockable = meta.IsNodeUnlockable(nodeId);
        bool activeBranch = data.branch == meta.GetActiveBranch();

        // --- couleur ---
        foreach (AccentTarget t in _accentTargets)
        {
            if (t == null || t.graphic == null) continue;
            Color c = accent; c.a = t.alpha;
            t.graphic.color = c;
        }

        // --- en-tête ---
        // Le cercle garde la couleur du personnage (comme le cadre du nœud sur l'arbre) : le "maîtrisé"
        // se lit dans la puce "NIVEAU 3 / 3" et le bouton, pas en changeant la couleur d'identité.
        if (_ring != null) _ring.color = accent;
        if (_icon != null)
        {
            _icon.sprite = icon;
            float k = 1f;
            if (_iconScales != null)
                foreach (IconScale s in _iconScales)
                    if (s != null && s.nodeId == nodeId) k = s.scale;
            _icon.rectTransform.localScale = new Vector3(k, k, 1f);
        }
        _name.text = Loc.T(data.displayName);
        SetChip(_chipOwner, owner, accent);
        SetChip(_chipKind, unique ? Loc.T("TALENT UNIQUE") : Loc.F("NIVEAU {0} / {1}", level, max), maxed ? SkillTreeStyle.Gold : accent);

        _description.text = Loc.T(data.description);
        // AJOUTÉ (2026-12-07, progression entre héros) - réduction de maître du prochain palier : pourquoi il coûte moins cher.
        if (!maxed && cost > 0)
        {
            System.Collections.Generic.List<int> masters = meta.GetMasteryHeroes(nodeId, level + 1);
            if (masters.Count > 0)
            {
                string who = MetaProgressionManager.GetCharacterDisplayName(masters[0]);
                if (masters.Count > 1) who = Loc.F("{0} et {1}", who, MetaProgressionManager.GetCharacterDisplayName(masters[1]));
                int pct = Mathf.RoundToInt(meta.GetMasteryDiscount(nodeId, level + 1) * 100f);
                _description.text += $"\n<size=88%><color=#{SkillTreeStyle.Hex(SkillTreeStyle.Gold)}>"
                    + (masters.Count > 1
                        ? Loc.F("Prix réduit de {0} % : {1} ont déjà débloqué ce palier dans leur branche", pct, who)
                        : Loc.F("Prix réduit de {0} % : {1} a déjà débloqué ce palier dans sa branche", pct, who))
                    + "</color></size>";
            }
        }

        // --- paliers ---
        _levelsGroup.SetActive(!unique);
        if (!unique)
        {
            string[] effects = { data.level1Desc, data.level2Desc, data.level3Desc };
            int[] costs = { data.costLevel1, data.costLevel2, data.costLevel3 };
            for (int i = 0; i < _levels.Length; i++)
            {
                int lvl = i + 1;
                bool owned = lvl <= level;
                bool next = lvl == level + 1;
                // MODIFIÉ (2026-12-07) - prix de chaque palier réduction de maître comprise
                int price = next && cost > 0 ? cost : meta.GetNodeCostAtLevel(nodeId, lvl);
                FillLevelRow(_levels[i], lvl, Loc.T(effects[i]), price, owned, next, accent);
            }
        }

        // --- prérequis ---
        List<string> pre = new List<string>();
        if (data.prerequisites != null) pre.AddRange(data.prerequisites);
        // AJOUTÉ (2026-10-27, refonte de l'économie) - condition de victoire (SkillTreeData.requiredWinTier) affichée comme
        // un prérequis de plus, sous les nœuds requis : nœuds du milieu, une victoire en Modéré ; nœud du haut, en Violent.
        bool winRow = data.requiredWinTier >= 0;
        int rowCount = pre.Count + (winRow ? 1 : 0);
        EnsurePrereqRows(rowCount);
        _prereqGroup.SetActive(rowCount > 0);
        for (int i = 0; i < _prereqs.Length; i++)
        {
            PrereqRow row = _prereqs[i];
            bool used = i < rowCount;
            row.root.SetActive(used);
            if (!used) continue;

            bool met;
            string what, detail;
            if (i < pre.Count)
            {
                SkillTreeData.NodeData p = SkillTreeData.Get(pre[i]);
                met = SkillTreeStyle.CurrentLevel(pre[i]) >= 1;
                what = p == null ? pre[i] : Loc.T(p.displayName);
                detail = p != null && p.isUnique ? Loc.T("débloqué") : Loc.T("niveau 1");
            }
            else
            {
                met = meta.IsNodeWinRequirementMet(nodeId);
                what = data.requiredWinTier >= (int)DifficultyTier.Violent ? Loc.T("Victoire en Violent") : Loc.T("Victoire en Modéré");
                // MODIFIÉ (2026-12-07) - victoire en Modéré : n'importe quel héros ; en Violent : le héros de la branche
                detail = data.requiredWinTier == (int)DifficultyTier.Moderate
                    ? Loc.T("avec n'importe quel héros")
                    : Loc.F("avec {0}", owner.Substring(0, 1) + owner.Substring(1).ToLowerInvariant());
            }
            row.text.text = $"{what}  <size=80%><color=#{SkillTreeStyle.Hex(SkillTreeStyle.Muted)}>{detail}</color></size>";
            // AJOUTÉ (2026-11-18) - « Победа на сложности «Умеренный» персонаж: Aether » touchait le bord de la fiche : la ligne rétrécit au besoin
            if (!row.text.enableAutoSizing) { row.text.fontSizeMax = row.text.fontSize; row.text.fontSizeMin = row.text.fontSize * 0.6f; row.text.enableAutoSizing = true; }
            row.text.color = met ? SkillTreeStyle.Body : SkillTreeStyle.Warn;
            row.pipRing.color = met ? accent : SkillTreeStyle.Warn;
            row.pipFill.gameObject.SetActive(met);
            row.pipFill.color = accent;
        }

        // --- achat ---
        FillPurchase(data, cost, gold, maxed, unlockable, activeBranch, owner, accent);
    }

    // La scène ne contient que 2 lignes de prérequis (SkillTreePageBuilder) ; le nœud du haut en demande 3 (ses 2 nœuds
    // requis + la victoire en Violent). Les lignes manquantes sont des copies de la dernière, juste en dessous (le groupe
    // est en mise en page verticale automatique).
    private void EnsurePrereqRows(int count)
    {
        if (_prereqs == null || _prereqs.Length == 0 || _prereqs.Length >= count) return;
        PrereqRow template = _prereqs[_prereqs.Length - 1];
        List<PrereqRow> rows = new List<PrereqRow>(_prereqs);
        while (rows.Count < count)
        {
            GameObject clone = Instantiate(template.root, template.root.transform.parent);
            clone.name = "Prereq" + (rows.Count + 1);
            clone.transform.SetSiblingIndex(rows[rows.Count - 1].root.transform.GetSiblingIndex() + 1);
            rows.Add(new PrereqRow
            {
                root = clone,
                pipRing = Twin(template.root, clone, template.pipRing),
                pipFill = Twin(template.root, clone, template.pipFill),
                text = Twin(template.root, clone, template.text)
            });
        }
        _prereqs = rows.ToArray();
    }

    // Même composant que "original" (enfant de "source"), retrouvé dans la copie "clone" par son chemin relatif.
    private static T Twin<T>(GameObject source, GameObject clone, T original) where T : Component
    {
        if (original == null) return null;
        string path = "";
        for (Transform t = original.transform; t != null && t != source.transform; t = t.parent)
            path = path.Length == 0 ? t.name : t.name + "/" + path;
        Transform found = path.Length == 0 ? clone.transform : clone.transform.Find(path);
        return found != null ? found.GetComponent<T>() : null;
    }

    private static void SetChip(Chip chip, string text, Color color)
    {
        if (chip == null || chip.root == null) return;
        chip.label.text = text;
        chip.border.color = color;
        chip.label.color = Color.white;
        // largeur ajustée au texte (la puce est en 9-slice)
        Vector2 pref = chip.label.GetPreferredValues(text);
        chip.root.sizeDelta = new Vector2(pref.x + 34f, chip.root.sizeDelta.y);
    }

    private void FillLevelRow(LevelRow row, int level, string effect, int price, bool owned, bool next, Color accent)
    {
        Color dim = new Color(SkillTreeStyle.Muted.r, SkillTreeStyle.Muted.g, SkillTreeStyle.Muted.b, 0.75f);

        row.tag.text = Loc.F("NIV {0}", level);
        row.effect.text = effect;

        if (owned)
        {
            row.highlight.color = new Color(accent.r, accent.g, accent.b, 0.0f);
            row.pipRing.color = accent;
            row.pipFill.gameObject.SetActive(true);
            row.pipFill.color = accent;
            row.tag.color = accent;
            row.effect.color = Color.white;
            row.right.text = Loc.T("ACQUIS");
            row.right.color = accent;
            row.coin.gameObject.SetActive(false);
        }
        else if (next)
        {
            row.highlight.color = new Color(SkillTreeStyle.Gold.r, SkillTreeStyle.Gold.g, SkillTreeStyle.Gold.b, 0.14f);
            row.pipRing.color = SkillTreeStyle.Gold;
            row.pipFill.gameObject.SetActive(false);
            row.tag.color = SkillTreeStyle.Gold;
            row.effect.color = Color.white;
            row.right.text = Loc.Int(price);
            row.right.color = SkillTreeStyle.Gold;
            row.coin.gameObject.SetActive(true);
            row.coin.color = Color.white;
        }
        else
        {
            row.highlight.color = new Color(1, 1, 1, 0);
            row.pipRing.color = SkillTreeStyle.EmptyRing;
            row.pipFill.gameObject.SetActive(false);
            row.tag.color = dim;
            row.effect.color = dim;
            row.right.text = Loc.Int(price);
            row.right.color = dim;
            row.coin.gameObject.SetActive(true);
            row.coin.color = new Color(1, 1, 1, 0.45f);
        }

        // AJOUTÉ (2026-11-18) - « ADQUIRIDO », « ERWORBEN »... : la mention de droite s'élargit vers la gauche à la largeur de son mot
        // (le bord droit ne bouge pas), au lieu de déborder de son cadre de 68 px.
        RectTransform rr = row.right.rectTransform;
        float rightEdge = rr.anchoredPosition.x + (1f - rr.pivot.x) * rr.sizeDelta.x;
        float want = Mathf.Max(68f, row.right.GetPreferredValues(row.right.text).x + 6f);
        rr.sizeDelta = new Vector2(want, rr.sizeDelta.y);
        rr.anchoredPosition = new Vector2(rightEdge - (1f - rr.pivot.x) * want, rr.anchoredPosition.y);
    }

    private void FillPurchase(SkillTreeData.NodeData data, int cost, int gold, bool maxed, bool unlockable,
                              bool activeBranch, string owner, Color accent)
    {
        bool hasCost = cost > 0;
        bool canBuy = false;
        string label, status = "";
        Color statusColor = SkillTreeStyle.Muted;

        if (maxed)
        {
            label = data.isUnique ? Loc.T("ACQUIS") : Loc.T("NIVEAU MAX");
            status = data.isUnique ? Loc.T("Ce talent est actif") : Loc.T("Cette compétence est au maximum");
            // CORRIGÉ (2026-10-18, retour utilisateur : trop de doré sur la page) - l'or reste réservé à la puce
            // "NIVEAU 3/3" juste au-dessus (voir SetChip) ; cette phrase descriptive repasse en gris neutre.
            statusColor = SkillTreeStyle.Muted;
        }
        else if (!SkillTreeStyle.IsCharacterUnlocked(data.branch))
        {
            // AJOUTÉ (2026-11-11) - personnage pas encore débloqué : le dire, plutôt que « sélectionne-le » (impossible)
            label = Loc.T("VERROUILLÉ");
            status = Loc.F("Débloquez {0} pour acheter cette compétence", owner);
            statusColor = SkillTreeStyle.Warn;
        }
        else if (!activeBranch)
        {
            label = Loc.T("INDISPONIBLE");
            status = Loc.F("Sélectionnez {0} dans l'onglet Personnages pour acheter", owner);
        }
        else if (!unlockable)
        {
            label = Loc.T("VERROUILLÉ");
            status = Loc.T("Débloquez d'abord les prérequis ci-dessus");
            statusColor = SkillTreeStyle.Warn;
        }
        else if (gold < cost)
        {
            label = Loc.T("OR INSUFFISANT");
            status = Loc.F("Il vous manque {0} or", cost - gold);
            statusColor = SkillTreeStyle.Warn;
        }
        else
        {
            label = Loc.T("ACHETER");
            canBuy = true;
        }

        // ligne coût : masquée quand il n'y a plus rien à acheter
        // La LIGNE entière disparaît (pas seulement ses éléments) : sinon elle garde ses 50 px et laisse un
        // vide entre le dernier séparateur et "VOTRE OR" ; la fiche, en mise en page automatique, rétrécit.
        _costLabel.transform.parent.gameObject.SetActive(hasCost);
        _costLabel.gameObject.SetActive(hasCost);
        _costValue.gameObject.SetActive(hasCost);
        _costCoin.gameObject.SetActive(hasCost);
        _afterValue.gameObject.SetActive(hasCost && canBuy);
        if (hasCost)
        {
            _costValue.text = Loc.Int(cost);
            _costValue.color = gold >= cost ? SkillTreeStyle.Gold : SkillTreeStyle.Warn;
        }
        _goldValue.text = Loc.Int(gold);                       // « 128 015 » : séparateur de milliers de la langue
        if (hasCost && canBuy) _afterValue.text = Loc.F("reste {0}", Loc.Int(gold - cost));

        _statusText.gameObject.SetActive(!string.IsNullOrEmpty(status));
        _statusText.text = status;
        _statusText.color = statusColor;

        _buyLabel.text = label;
        _buyButton.interactable = canBuy;
        // MODIFIÉ (2026-12-24) - rendu commun des boutons parchemin (ParchmentLabel) : brun sans contour noir / crème sur
        // parchemin éteint opaque (avant : #323232 + contour noir, et parchemin éteint violacé à 90 %).
        if (!_buyLabelPrepared) { ParchmentLabel.Prepare(_buyLabel); _buyLabelPrepared = true; }
        ParchmentLabel.Apply(_buyLabel, canBuy);
        if (_buyImage != null) _buyImage.color = canBuy ? Color.white : ParchmentLabel.DisabledTint;
    }
}
