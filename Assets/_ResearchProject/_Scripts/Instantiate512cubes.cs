using UnityEngine;
using UnityEngine.UIElements;

public class Instantiate : MonoBehaviour
{
    public uint _binCount = 512;
    public GameObject _sampleCubePrefab;
    GameObject[] _sampleCube = new GameObject[512];
    public float _maxScale;
    public float _radius = 100f;
    public float _width;
    public float _angleStep;



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _width = 2f * Mathf.PI * _radius / _binCount;
        _angleStep = 360f / _binCount;
        for (int i = 0; i < _binCount; i++)
       {
           GameObject _instanceSampleCube = (GameObject)Instantiate(_sampleCubePrefab, this.transform.position, Quaternion.Euler(0f, 0f, 0f));
           _instanceSampleCube.transform.parent = this.transform;
           _instanceSampleCube.name = "SampleCube" + i;
            this.transform.eulerAngles = new Vector3(0, -_angleStep * i, 0);
            _instanceSampleCube.transform.position = Vector3.forward * _radius;
            _sampleCube[i] = _instanceSampleCube;
        }
    }

    // Update is called once per frame
    void Update()
    {
       for (int i = 0; i < _binCount; i++)
       {
           if (_sampleCube != null)
           {
               _sampleCube[i].transform.localScale = new Vector3(_width, (AudioPeer._samples[i] * _maxScale) + 2, 1);
           }
        }
    }
}
