using UnityEngine;

public class Instantiate : MonoBehaviour
{
    public int _rows = 16;
    public int _columns = 32;          // must be divisible by 4
    public GameObject _sampleCubePrefab;
    public AudioPeer[] _stems = new AudioPeer[4];
    public float _maxScale = 300f;
    public float _radius = 100f;
    [Range(0.1f, 1f)] public float _fill = 0.9f;

    public float _minFreq = 40f;
    public float _maxFreq = 8000f;
    public float _highBoost = 4f;

    int[] _binStart;
    int[] _binEnd;
    float[] _gain;
    int[] _stemOf;

    GameObject[] _sampleCube;
    Vector3[] _dir;
    float[] _widthX;
    float _depth;

    void Start()
    {
        if (_columns % 4 != 0)
            Debug.LogWarning("_columns should be divisible by 4 so the stems get equal quarters.");

        int count = _rows * _columns;
        int colsPerStem = _columns / 4;
        int perStem = _rows * colsPerStem;

        _sampleCube = new GameObject[count];
        _dir = new Vector3[count];
        _widthX = new float[count];
        _binStart = new int[count];
        _binEnd = new int[count];
        _gain = new float[count];
        _stemOf = new int[count];

        float binHz = (AudioSettings.outputSampleRate / 2f) / 512f;
        float dTheta = 2f * Mathf.PI / _columns;
        float dElev = (Mathf.PI / 2f) / _rows;
        _depth = _radius * dElev * _fill;

        for (int i = 0; i < count; i++)
        {
            int row = i / _columns;
            int col = i % _columns;

            // which quarter, and the cube's index inside that quarter
            int stem = Mathf.Min(col / colsPerStem, 3);
            int j = row * colsPerStem + (col % colsPerStem);

            // frequency band for that index (same log scale as before)
            float t0 = j / (float)perStem;
            float t1 = (j + 1) / (float)perStem;
            float f0 = _minFreq * Mathf.Pow(_maxFreq / _minFreq, t0);
            float f1 = _minFreq * Mathf.Pow(_maxFreq / _minFreq, t1);

            _stemOf[i] = stem;
            _binStart[i] = Mathf.Clamp(Mathf.FloorToInt(f0 / binHz), 0, 511);
            _binEnd[i] = Mathf.Clamp(Mathf.CeilToInt(f1 / binHz), _binStart[i] + 1, 512);
            _gain[i] = Mathf.Lerp(1f, _highBoost, t0);

            // dome position
            float elev = (row + 0.5f) * dElev;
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
            _dir[i] = dir;
            _widthX[i] = _radius * Mathf.Cos(elev) * dTheta * _fill;
        }
    }

    void Update()
    {
        for (int i = 0; i < _sampleCube.Length; i++)
        {
            float[] spectrum = _stems[_stemOf[i]]._samples;

            float sum = 0f;
            for (int b = _binStart[i]; b < _binEnd[i]; b++) sum += spectrum[b];
            float level = sum / (_binEnd[i] - _binStart[i]) * _gain[i];

            float h = Mathf.Min((level * _maxScale) + 2f, _radius);

            _sampleCube[i].transform.localScale = new Vector3(_widthX[i], -h, _depth);
            //_sampleCube[i].transform.position = transform.position + _dir[i] * (_radius - h * 0.5f);
        }
    }
}