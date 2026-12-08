using UnityEngine;

// Подбираемый ключ: плавно покачивается и при касании игроком попадает в KeyRing.
public class Key : MonoBehaviour
{
    [SerializeField] private KeyColor color = KeyColor.Gold;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    [SerializeField] private float bobHeight = 0.15f;
    [SerializeField] private float bobSpeed = 2.5f;

    private Vector3 startPosition;
    private bool collected;

    private void Start()
    {
        startPosition = transform.position;
    }

    private void Update()
    {
        transform.position = startPosition + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collected || !collision.TryGetComponent(out PlayerMovement _))
        {
            return;
        }

        collected = true;
        KeyRing.Add(color);

        // Объект сейчас уничтожится, поэтому звук проигрываем отдельно, рядом с камерой
        if (pickupSound != null && Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, Camera.main.transform.position, volume);
        }

        Destroy(gameObject);
    }
}
