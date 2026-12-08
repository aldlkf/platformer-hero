using UnityEngine;

// Маятник: объект (точка подвеса) качается вокруг своей оси Z по синусоиде.
// Шар-ловушка и цепь — дочерние объекты, висящие под точкой подвеса.
public class Pendulum : MonoBehaviour
{
    // Максимальный угол отклонения от вертикали, в градусах
    [SerializeField] private float amplitude = 55f;
    // Время полного качания туда-обратно, в секундах
    [SerializeField] private float period = 3.2f;
    // Сдвиг фазы (0..1), чтобы несколько маятников качались вразнобой
    [SerializeField, Range(0f, 1f)] private float phase = 0f;

    private void Update()
    {
        float t = Time.timeSinceLevelLoad / period + phase;
        float angle = amplitude * Mathf.Sin(t * 2f * Mathf.PI);
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
