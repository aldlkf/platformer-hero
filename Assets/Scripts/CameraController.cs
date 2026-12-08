using UnityEngine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private Transform player;
    // Чем меньше значение, тем жёстче камера следует за игроком
    [SerializeField] private float smoothTime = 0.15f;

    [Header("Bounds (optional)")]
    // Если включено, камера не показывает ничего за пределами прямоугольника уровня
    [SerializeField] private bool useBounds = false;
    [SerializeField] private Vector2 boundsMin = new Vector2(-10f, -10f);
    [SerializeField] private Vector2 boundsMax = new Vector2(10f, 10f);

    private Vector3 velocity;
    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    // LateUpdate: камера двигается после того, как игрок уже сдвинулся — нет дрожания
    private void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        Vector3 target = ClampToBounds(new Vector3(player.position.x, player.position.y, transform.position.z));
        transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, smoothTime);
    }

    private Vector3 ClampToBounds(Vector3 target)
    {
        if (!useBounds || cam == null || !cam.orthographic)
        {
            return target;
        }

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        target.x = ClampAxis(target.x, boundsMin.x + halfWidth, boundsMax.x - halfWidth);
        target.y = ClampAxis(target.y, boundsMin.y + halfHeight, boundsMax.y - halfHeight);
        return target;
    }

    // Если уровень уже экрана, просто держим камеру по центру
    private static float ClampAxis(float value, float min, float max) =>
        min > max ? (min + max) / 2f : Mathf.Clamp(value, min, max);
}