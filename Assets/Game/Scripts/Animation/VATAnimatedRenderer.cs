using UnityEngine;

// AJOUTÉ (2026-10-05) - pilote d'exécution de "LA solution" perf (texture d'animation GPU), voir NOTES.md.
// Remplace Animator + SkinnedMeshRenderer : ce composant tourne sur un MeshRenderer/MeshFilter classiques (mesh
// statique cuit par VATBaker.cs), et se contente d'avancer un numéro de frame par instance (_VatFrame, lu par
// VATLit.shader) - aucun calcul de squelette, aucune évaluation d'Animator, à aucun moment.
//
// Déphasage aléatoire par instance (_instanceTimeOffset) : sans ça, 100 ennemis nés au même tic de spawn
// animeraient en parfaite synchronisation - visuellement une "armée de robots", pas une horde vivante.
[RequireComponent(typeof(MeshRenderer))]
public class VATAnimatedRenderer : MonoBehaviour
{
    [System.Serializable]
    public struct ClipRange
    {
        public string clipName;
        public int startFrame;
        public int frameCount;
        public float length;
    }

    [SerializeField] private VATClipSet _clipSet;
    // AJOUTÉ (2026-10-05, intégration jeu réel) - pont avec EnemyAnimatorController.SetAttacking(bool), qui
    // jusqu'ici ne parlait qu'à un Animator classique ("IsAttacking" bool). Noms configurables par ennemi car
    // les clips n'ont pas le même nom partout (Bite pour le Loup, Shot pour le Goblin, Tail Attack pour le
    // Kaiju...). Idle vide = retombe sur le 1er clip du jeu de clips (comportement déjà existant d'OnEnable).
    [SerializeField] private string _idleClipName = "";
    [SerializeField] private string _attackClipName = "Attack";
    // AJOUTÉ (2026-10-06) - retour utilisateur (Goblin uniquement) : "si le goblin est en position de tir, il est
    // orienté à Y=-30 pour son VAT_Mesh" - un choix de pose VISUELLE en position de tir (le corps se tourne un peu
    // plus, indépendamment de l'orientation réelle de visée déjà gérée par la racine/EnemyShooter). Valeur par
    // défaut 0 = AUCUN effet pour les 5 autres ennemis (champ générique, mais seul le prefab Goblin a cette valeur
    // à -30 dans son Inspector - rien d'autre n'y touche).
    [SerializeField] private float _attackLocalYRotation = 0f;

    // AJOUTÉ (2026-11-28, retour utilisateur : « la morsure d'un loup doit être sur le moment où il se prend les dégâts ») -
    // moment d'impact dans le clip d'attaque (0..1), mesuré sur les images cuites ; < 0 = pas d'impact synchronisé.
    [SerializeField] private float _attackImpact = -1f;
    private float _attackSpeed = 1f;
    private int _impactsReached, _impactsConsumed;
    public bool HasImpact => _attackImpact >= 0f;
    public string CurrentClipName => _hasClip ? _currentClip.clipName : "";
    public float ClipPhase => _hasClip && _currentClip.length > 0f ? _time / _currentClip.length % 1f : 0f;

    // Vrai une fois par boucle d'attaque, à l'image d'impact.
    public bool ConsumeImpact()
    {
        if (_impactsConsumed >= _impactsReached) return false;
        _impactsConsumed = _impactsReached;
        return true;
    }

    private MeshRenderer _renderer;
    private MaterialPropertyBlock _props;
    private static readonly int VatFrameID = Shader.PropertyToID("_VatFrame");
    private static readonly int VatFrameNextID = Shader.PropertyToID("_VatFrameNext");

    private ClipRange _currentClip;
    private bool _hasClip;
    private float _time;
    private float _instanceTimeOffset;
    private bool _paused;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _props = new MaterialPropertyBlock();
        _instanceTimeOffset = Random.Range(0f, 1f);
    }

    // AJOUTÉ (2026-11-22, Gobelin doré) - vitesse de lecture de l'animation (1,8 : il court sans arrêt). Remise à 1 à chaque
    // sortie du pool.
    public float PlaybackSpeed { get; set; } = 1f;

    private void OnEnable()
    {
        PlaybackSpeed = 1f;
        _paused = false;
        _attackSpeed = 1f;
        _impactsReached = _impactsConsumed = 0;
        _hasClip = false; // un ennemi qui revient du pool ne doit pas garder la frame de sa vie precedente
        if (_clipSet != null && _clipSet.clips != null && _clipSet.clips.Length > 0)
        {
            string idle = string.IsNullOrEmpty(_idleClipName) ? _clipSet.clips[0].clipName : _idleClipName;
            SetClip(idle);
            _time = _instanceTimeOffset * Mathf.Max(0.01f, _currentClip.length);
        }
    }

    // AJOUTÉ - equivalent VAT de EnemyAnimatorController.SetAttacking(bool) (qui appelait auparavant
    // Animator.SetBool("IsAttacking", ...)). Pont transparent : EnemyBase/EnemyShooter/etc. n'ont pas changé une
    // ligne, EnemyAnimatorController route juste vers l'un ou l'autre selon ce qui est present sur le prefab.
    // loopSeconds > 0 : la boucle d'attaque dure exactement ce temps (une morsure par délai de dégâts).
    public void SetAttacking(bool isAttacking, float loopSeconds = 0f)
    {
        string idle = string.IsNullOrEmpty(_idleClipName) && _clipSet != null && _clipSet.clips.Length > 0
            ? _clipSet.clips[0].clipName
            : _idleClipName;
        SetClip(isAttacking ? _attackClipName : idle);
        _attackSpeed = isAttacking && loopSeconds > 0f && _hasClip ? _currentClip.length / loopSeconds : 1f;

        transform.localRotation = Quaternion.Euler(0f, isAttacking ? _attackLocalYRotation : 0f, 0f);
    }

    public void SetClip(string clipName)
    {
        if (_clipSet == null || _clipSet.clips == null) return;

        for (int i = 0; i < _clipSet.clips.Length; i++)
        {
            if (_clipSet.clips[i].clipName == clipName)
            {
                bool isNewClip = !_hasClip || _currentClip.clipName != clipName;
                _currentClip = _clipSet.clips[i];
                _hasClip = true;
                if (isNewClip) { _time = 0f; _impactsReached = _impactsConsumed = 0; _attackSpeed = 1f; }
                return;
            }
        }
    }

    public void SetPaused(bool paused) => _paused = paused;

    // AJOUTÉ (2026-11-28) - repos à la mort du joueur : plus d'attaque. Les volants continuent de battre des ailes (« Flap »),
    // les autres n'ont pas de clip de repos : ils se posent sur la première image de leur clip de base.
    public void EnterIdle()
    {
        SetAttacking(false);
        _attackSpeed = 1f;
        bool hovering = _hasClip && (_currentClip.clipName == "Flap" || _currentClip.clipName == "Idle");
        if (!hovering) _time = 0f;
        _paused = !hovering;
        _impactsConsumed = _impactsReached;
    }

    // AJOUTÉ - expose la frame courante pour VATBoneAttachment (objets tenus en main - sarbacane du Goblin etc.)
    // qui doivent suivre la MÊME frame que le corps, sans dupliquer le calcul de temps/bouclage ci-dessus.
    public int CurrentFrame { get; private set; } = -1;

    private void Update()
    {
        if (!_hasClip || _currentClip.frameCount <= 0) return;

        if (!_paused)
            _time += Time.deltaTime * PlaybackSpeed * _attackSpeed;

        float length = Mathf.Max(0.0001f, _currentClip.length);
        if (_attackImpact >= 0f && _currentClip.clipName == _attackClipName)
            _impactsReached = Mathf.Max(_impactsReached, Mathf.FloorToInt(_time / length - _attackImpact) + 1);
        float loopedTime = _time % length;
        float normalized = loopedTime / length;
        float exact = normalized * _currentClip.frameCount;
        int frameInClip = Mathf.Clamp(Mathf.FloorToInt(exact), 0, _currentClip.frameCount - 1);
        int frame = _currentClip.startFrame + frameInClip;
        CurrentFrame = frame;

        // MODIFIÉ (2026-11-11) - interpolation entre deux images de cuisson (VATCommon.hlsl) : partie décimale = avancement
        // vers l'image suivante, qui reboucle sur la première image du clip.
        float blend = Mathf.Clamp(exact - frameInClip, 0f, 0.999f);
        int next = _currentClip.startFrame + (frameInClip + 1) % _currentClip.frameCount;

        _renderer.GetPropertyBlock(_props);
        _props.SetFloat(VatFrameID, frame + blend);
        _props.SetFloat(VatFrameNextID, next);
        _renderer.SetPropertyBlock(_props);
    }
}
