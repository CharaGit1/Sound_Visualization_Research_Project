using UnityEngine;

public class Instantiate : MonoBehaviour
{
    public enum VisMode { MultiStem, SingleMix }

    [Header("Layout")]
    public int _rows = 16;
    public int _columns = 32;          // must be divisible by 4
    public GameObject _sampleCubePrefab;
    public float _radius = 100f;
    [Range(0.1f, 1f)] public float _fill = 0.9f;

    [Header("Audio")]
    public AudioPeer[] _stems = new AudioPeer[4];
    public AudioPeer _original;        // the full track

    [Header("Response")]
    public float _maxScale = 300f;
    public float _minFreq = 40f;
    public float _maxFreq = 8000f;
    public float _highBoost = 4f;
    public float _attack = 20f;    // how fast bars rise
    public float _release = 5f;    // how fast bars fall

    [Header("Frequency layout")]
    public bool _flipFrequency = false;   // false: low at the rim, high at the top. true: reversed
    public KeyCode _flipKey = KeyCode.F;

    [Header("Mode and colour")]
    public VisMode _mode = VisMode.MultiStem;
    public Color[] _stemColors = { Color.red, Color.cyan, Color.yellow, Color.magenta };
    public Color _singleColor = Color.white;
    public KeyCode _toggleKey = KeyCode.M;
    public Gradient[] _stemGradients = new Gradient[4];
    public Gradient _singleGradient;
    public bool _useGradients = true;      // untick for flat stem colours
    public bool _autoGradients = true;     // build gradients from the colours above (untick to use your own)
    [Range(0f, 1f)] public float _lowDarken = 0.25f;

    [Header("Emission")]
    public bool _emissive = true;
    [Range(0f, 10f)] public float _emissionIntensity = 2f;
    public float _glowMin = 0.3f;     // emission multiplier for a short bar
    public float _glowMax = 3f;       // emission multiplier for a long bar

    [Header("Dust Emission")]
    public bool _dustEnabled = true;        // untick to turn the dust off
    public KeyCode _dustKey = KeyCode.P;
    public ParticleSystem _dust;
    public float _fallSpeedMin = 20f;       // length units per second; slower falls make no dust
    public float _dustMinLength = 5f;       // bars shorter than this never shed
    public float _dustPerUnit = 0.05f;      // particles per unit of length lost
    public int _dustMaxPerBar = 3;          // cap per bar per frame
    public float _dustLifetime = 1.2f;
    public float _dustSize = 2f;
    public float _dustSpeed = 6f;           // drift inward
    public float _dustSpread = 2f;          // sideways scatter

    float[] _smooth;
    float[] _dustAcc;
    float[] _freqT;
    Color[] _color;

    int[] _binStart;
    int[] _binEnd;
    float[] _gain;
    int[] _stemOf;

    GameObject[] _sampleCube;
    Renderer[] _renderers;
    Vector3[] _dir;
    float[] _widthX;
    float _depth;

    AudioSource _origSource;
    AudioSource[] _stemSources;
    VisMode _appliedMode;
    bool _appliedFlip;

    void Start()
    {
        if (_columns % 4 != 0)
            Debug.LogWarning("_columns should be divisible by 4 so the stems get equal quarters.");

        _origSource = _original.GetComponent<AudioSource>();
        _stemSources = new AudioSource[_stems.Length];
        for (int k = 0; k < _stems.Length; k++)
            _stemSources[k] = _stems[k].GetComponent<AudioSource>();

        int count = _rows * _columns;
        int colsPerStem = _columns / 4;

        _sampleCube = new GameObject[count];
        _renderers = new Renderer[count];
        _dir = new Vector3[count];
        _widthX = new float[count];
        _binStart = new int[count];
        _binEnd = new int[count];
        _gain = new float[count];
        _stemOf = new int[count];
        _smooth = new float[count];
        _dustAcc = new float[count];
        _freqT = new float[count];
        _color = new Color[count];

        float dTheta = 2f * Mathf.PI / _columns;
        float dElev = (Mathf.PI / 2f) / _rows;
        _depth = _radius * dElev * _fill;

        for (int i = 0; i < count; i++)
        {
            int row = i / _columns;
            int col = i % _columns;

            // which quarter the cube belongs to
            _stemOf[i] = Mathf.Min(col / colsPerStem, 3);

            // dome position
            float elev = (row + 0.5f) * dElev;     // 0 = rim, 90° = top
            float theta = col * dTheta;

            Vector3 dir = new Vector3(
                Mathf.Cos(elev) * Mathf.Cos(theta),
                Mathf.Sin(elev),
                Mathf.Cos(elev) * Mathf.Sin(theta));

            Vector3 meridian = new Vector3(
                -Mathf.Sin(elev) * Mathf.Cos(theta),
                Mathf.Cos(elev),
                -Mathf.Sin(elev) * Mathf.Sin(theta));

            GameObject cube = Instantiate(
                _sampleCubePrefab,
                transform.position + dir * _radius,
                Quaternion.LookRotation(meridian, dir),
                transform);

            cube.name = "SampleCube" + i;
            _sampleCube[i] = cube;
            _renderers[i] = cube.GetComponentInChildren<Renderer>();
            _dir[i] = dir;
            _widthX[i] = _radius * Mathf.Cos(elev) * dTheta * _fill;
        }

        // frequency band of every cube (depends on the flip setting)
        ComputeBands();
        _appliedFlip = _flipFrequency;

        if (_autoGradients)
        {
            for (int k = 0; k < _stemGradients.Length; k++)
                _stemGradients[k] = MakeGradient(_stemColors[k % _stemColors.Length]);
            _singleGradient = MakeGradient(_singleColor);
        }

        ApplyColors();
        ApplyAudio(false);
    }

    // which frequency range each cube listens to; flipped puts low frequencies at the top
    void ComputeBands()
    {
        int colsPerStem = _columns / 4;
        int perStem = _rows * colsPerStem;
        float binHz = (AudioSettings.outputSampleRate / 2f) / 512f;

        for (int i = 0; i < _rows * _columns; i++)
        {
            int row = i / _columns;
            int col = i % _columns;

            int r = _flipFrequency ? (_rows - 1 - row) : row;
            int j = r * colsPerStem + (col % colsPerStem);

            float t0 = j / (float)perStem;
            float t1 = (j + 1) / (float)perStem;
            _freqT[i] = (t0 + t1) * 0.5f;   // 0 = lowest band of the quarter, 1 = highest

            float f0 = _minFreq * Mathf.Pow(_maxFreq / _minFreq, t0);
            float f1 = _minFreq * Mathf.Pow(_maxFreq / _minFreq, t1);

            _binStart[i] = Mathf.Clamp(Mathf.FloorToInt(f0 / binHz), 0, 511);
            _binEnd[i] = Mathf.Clamp(Mathf.CeilToInt(f1 / binHz), _binStart[i] + 1, 512);
            _gain[i] = Mathf.Lerp(1f, _highBoost, t0);
        }
    }

    // dark at the low end, the base colour in the middle, a slight tint at the high end
    Gradient MakeGradient(Color c)
    {
        Color low = c * _lowDarken; low.a = 1f;
        Color high = Color.Lerp(c, Color.white, 0.1f);

        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(low, 0f), new GradientColorKey(c, 0.5f), new GradientColorKey(high, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    [ContextMenu("Apply colours")]
    void ApplyColors()
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null) continue;

            Color c;
            if (_mode == VisMode.MultiStem)
            {
                Gradient g = _stemGradients[_stemOf[i] % _stemGradients.Length];
                c = (_useGradients && g != null)
                    ? g.Evaluate(_freqT[i])
                    : _stemColors[_stemOf[i] % _stemColors.Length];
            }
            else
            {
                c = (_useGradients && _singleGradient != null)
                    ? _singleGradient.Evaluate(_freqT[i])
                    : _singleColor;
            }

            _color[i] = c;

            Material m = _renderers[i].material;
            m.color = c;

            if (_emissive)
            {
                Color e = c * _emissionIntensity;
                if (m.HasProperty("_EmissionColor"))          // Built-in Standard and URP Lit
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", e);
                }
                else if (m.HasProperty("_EmissiveColor"))     // HDRP Lit
                {
                    m.SetColor("_EmissiveColor", e);
                }
            }
            else if (m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", Color.black);
            }
        }
        _appliedMode = _mode;
    }

    void ApplyAudio(bool keepTime)
    {
        // carry the playback position over so the song continues where it was
        float t = 0f;
        if (keepTime)
            t = _mode == VisMode.MultiStem ? _origSource.time : _stemSources[0].time;

        if (_mode == VisMode.MultiStem)
        {
            _origSource.Pause();
            foreach (var s in _stemSources) { s.time = t; s.Play(); }
        }
        else
        {
            foreach (var s in _stemSources) s.Pause();
            _origSource.time = t;
            _origSource.Play();
        }
    }

    void EmitDust(int i, float h, float hPrev, int n)
    {
        for (int k = 0; k < n; k++)
        {
            // a point somewhere along the section the bar just lost
            float along = Random.value;
            float r = _radius - Mathf.Lerp(h, hPrev, along);

            var ep = new ParticleSystem.EmitParams();
            ep.position = transform.position + _dir[i] * r + Random.insideUnitSphere * (_widthX[i] * 0.25f);
            ep.velocity = -_dir[i] * _dustSpeed + Random.insideUnitSphere * _dustSpread;
            ep.startLifetime = _dustLifetime * Random.Range(0.7f, 1.2f);
            ep.startSize = _dustSize * Random.Range(0.6f, 1.2f);
            ep.startColor = _color[i];
            _dust.Emit(ep, 1);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(_dustKey)) _dustEnabled = !_dustEnabled;

        if (Input.GetKeyDown(_toggleKey))
            _mode = _mode == VisMode.MultiStem ? VisMode.SingleMix : VisMode.MultiStem;

        if (Input.GetKeyDown(_flipKey))
            _flipFrequency = !_flipFrequency;

        if (_flipFrequency != _appliedFlip)
        {
            _appliedFlip = _flipFrequency;
            ComputeBands();
            ApplyColors();
        }

        if (_mode != _appliedMode)
        {
            ApplyAudio(true);
            ApplyColors();
        }

        // when the dust is switched off, wipe whatever is still in the air
        if (!_dustEnabled && _dust != null && _dust.particleCount > 0)
            _dust.Clear();

        for (int i = 0; i < _sampleCube.Length; i++)
        {
            float[] spectrum = _mode == VisMode.MultiStem
                ? _stems[_stemOf[i]]._samples
                : _original._samples;

            float sum = 0f;
            for (int b = _binStart[i]; b < _binEnd[i]; b++) sum += spectrum[b];
            float level = sum / (_binEnd[i] - _binStart[i]) * _gain[i];

            float prev = _smooth[i];
            float target = level * _maxScale;
            float speed = target > _smooth[i] ? _attack : _release;
            _smooth[i] = Mathf.Lerp(_smooth[i], target, 1f - Mathf.Exp(-speed * Time.deltaTime));

            float h = Mathf.Min(_smooth[i] + 2f, _radius);
            float hPrev = Mathf.Min(prev + 2f, _radius);

            // signed speed in length units per second: negative = moving back down
            float vel = (_smooth[i] - prev) / Mathf.Max(Time.deltaTime, 0.0001f);
            float lost = hPrev - h;

            if (_emissive)
            {
                float glow = Mathf.Lerp(_glowMin, _glowMax, Mathf.Clamp01(_smooth[i] / (_radius * 0.5f)));
                _renderers[i].material.SetColor("_EmissionColor", _color[i] * glow);
            }

            // dust only from the length lost while a real bar falls back
            if (_dustEnabled && _dust != null && vel < -_fallSpeedMin && prev > _dustMinLength && lost > 0f)
            {
                _dustAcc[i] += lost * _dustPerUnit;
                int whole = Mathf.FloorToInt(_dustAcc[i]);
                _dustAcc[i] -= whole;
                int n = Mathf.Min(whole, _dustMaxPerBar);
                if (n > 0) EmitDust(i, h, hPrev, n);
            }
            else
            {
                _dustAcc[i] = 0f;
            }

            // pivot at the base, negative Y grows the bar toward the centre
            _sampleCube[i].transform.localScale = new Vector3(_widthX[i], -h, _depth);
        }
    }
}