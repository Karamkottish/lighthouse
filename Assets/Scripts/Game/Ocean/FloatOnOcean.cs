using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>Keeps a small object (a buoy) on the wave surface, with a gentle tilt. Visual only.</summary>
    public sealed class FloatOnOcean : MonoBehaviour
    {
        [SerializeField] float heightOffset = 0f;
        [SerializeField] float tilt = 6f;

        Vector3 restPosition;
        float phase;

        void Awake()
        {
            restPosition = transform.position;
            phase = Random.value * 10f;
        }

        void Update()
        {
            OceanSurface ocean = OceanSurface.Active;
            float h = ocean != null ? ocean.HeightAt(restPosition) : 0f;
            transform.position = new Vector3(restPosition.x, h + heightOffset, restPosition.z);
            float t = Time.time + phase;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * tilt, 0f, Mathf.Cos(t * 1.1f) * tilt);
        }
    }
}
