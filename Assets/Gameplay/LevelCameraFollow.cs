using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class LevelCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset = new Vector2(1.5f, 1.8f);
    [SerializeField] private Rect levelBounds = new Rect(0f, -1f, 120f, 18f);
    [SerializeField, Min(0.01f)] private float smoothTime = 0.18f;
    private Vector3 velocity;
    private Camera view;

    private void Awake()
    {
        view = GetComponent<Camera>();
        if (target != null) transform.position = DesiredPosition();
    }

    private void LateUpdate()
    {
        if (target == null || Time.timeScale == 0f) return;
        transform.position = Vector3.SmoothDamp(transform.position, DesiredPosition(), ref velocity, smoothTime);
    }

    private Vector3 DesiredPosition()
    {
        float halfHeight = view.orthographicSize;
        float halfWidth = halfHeight * view.aspect;
        float x = levelBounds.width <= halfWidth * 2f ? levelBounds.center.x :
            Mathf.Clamp(target.position.x + offset.x, levelBounds.xMin + halfWidth, levelBounds.xMax - halfWidth);
        float y = levelBounds.height <= halfHeight * 2f ? levelBounds.center.y :
            Mathf.Clamp(target.position.y + offset.y, levelBounds.yMin + halfHeight, levelBounds.yMax - halfHeight);
        return new Vector3(x, y, transform.position.z);
    }
}
