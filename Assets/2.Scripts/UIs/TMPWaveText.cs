using TMPro;
using UnityEngine;

/// <summary>
/// TextMeshPro 글자를 한 글자씩 물결처럼 위아래로 흔든다 (로고용)
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class TMPWaveText : MonoBehaviour
{
    [SerializeField] float _height = 6f;
    [SerializeField] float _speed = 2.5f;
    [Tooltip("글자 사이의 박자 차이")]
    [SerializeField] float _phasePerChar = 0.45f;
    [Tooltip("글자가 기울어지는 정도 (도)")]
    [SerializeField] float _tilt = 3f;

    TMP_Text _text;

    void Awake() => _text = GetComponent<TMP_Text>();

    void LateUpdate()
    {
        _text.ForceMeshUpdate();
        var info = _text.textInfo;
        float t = Time.time * _speed;

        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;

            var verts = info.meshInfo[ch.materialReferenceIndex].vertices;
            int v = ch.vertexIndex;
            Vector3 center = (verts[v] + verts[v + 2]) * 0.5f;
            float phase = t + i * _phasePerChar;
            var m = Matrix4x4.TRS(new Vector3(0f, Mathf.Sin(phase) * _height, 0f),
                                  Quaternion.Euler(0f, 0f, Mathf.Cos(phase) * _tilt), Vector3.one);
            for (int k = 0; k < 4; k++)
                verts[v + k] = m.MultiplyPoint3x4(verts[v + k] - center) + center;
        }

        for (int i = 0; i < info.meshInfo.Length; i++)
        {
            info.meshInfo[i].mesh.vertices = info.meshInfo[i].vertices;
            _text.UpdateGeometry(info.meshInfo[i].mesh, i);
        }
    }
}
