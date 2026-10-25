using UnityEngine;

public class Instantiate : MonoBehaviour
{
    public int _rows = 16;        // rings from rim to top
    public int _columns = 32;     // cubes around each ring (rows x columns <= 512)
    public GameObject _sampleCubePrefab;
    public float _maxScale = 10f;
    public float _radius = 100f;
    [Range(0.1f, 1f)] public float _fill = 0.9f;   // < 1 leaves a gap, so the grid stays visible

    public float _minFreq = 40f;
    public float _maxFreq = 8000f;
    public float _highBoost = 4f;   // extra gain at the top, because treble is quieter

   

    int[] _binStart;
    int[] _binEnd;
    float[] _gain;

    GameObject[] _sampleCube;
    Vector3[] _dir;
    float[] _widthX;
    float _depth;

    void Start()
    {
        int count = Mathf.Min(_rows * _columns, 512);
        _sampleCube = new GameObject[count];
        _dir = new Vector3[count];
        _widthX = new float[count];

        // frequency bands
        _binStart = new int[count];
        _binEnd = new int[count];
        _gain = new float[count];

        float binHz = (AudioSettings.outputSampleRate / 2f) / 512f;

        for (int i = 0; i < count; i++)
        {
            float t0 = i / (float)count;
            float t1 = (i + 1) / (float)count;
            float f0 = _minFreq * Mathf.Pow(_maxFreq / _minFreq, t0);
            float f1 = _minFreq * Mathf.Pow(_maxFreq / _minFreq, t1);

            _binStart[i] = Mathf.Clamp(Mathf.FloorToInt(f0 / binHz), 0, 511);
            _binEnd[i] = Mathf.Clamp(Mathf.CeilToInt(f1 / binHz), _binStart[i] + 1, 512);
            _gain[i] = Mathf.Lerp(1f, _highBoost, t0);
        }

        // dome layout
        float dTheta = 2f * Mathf.PI / _columns;
        float dElev = (Mathf.PI / 2f) / _rows;
        _depth = _radius * dElev * _fill;

        for (int i = 0; i < count; i++)
        {
            int row = i / _columns;
            int col = i % _columns;
            float elev = (row + 0.5f) * dElev;     // 0 = rim, 90° = top
            float theta = col * dTheta;

            Vector3 dir = new Vector3(
                Mathf.Cos(elev) * Mathf.Cos(theta),
                Mathf.Sin(elev),
                Mathf.Cos(elev) * Mathf.Sin(theta));

            // direction running up the dome, used to orient each cube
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
            _widthX[i] = _radius * Mathf.Cos(elev) * dTheta * _fill;   // narrower near the top
        }
    }

    void Update()
    {

        for (int i = 0; i < _sampleCube.Length; i++)
        {
            float sum = 0f;
            for (int b = _binStart[i]; b < _binEnd[i]; b++) sum += AudioPeer._samples[b];
            float level = sum / (_binEnd[i] - _binStart[i]) * _gain[i];

            float h = (level * _maxScale) + 2f;

            _sampleCube[i].transform.localScale = new Vector3(_widthX[i], h, _depth);
            _sampleCube[i].transform.position = transform.position + _dir[i] * (_radius - h * 0.5f);
        }
    }
}