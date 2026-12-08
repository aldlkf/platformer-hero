using System.Collections;
using UnityEngine;

// Запертая дверь/люк. Открывается, когда игрок касается её с нужным ключом.
// Без ключа проигрывается звук «заперто».
public class KeyDoor : MonoBehaviour
{
    [SerializeField] private KeyColor requiredKey = KeyColor.Gold;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip lockedSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField] private float openDuration = 0.5f;
    // Чтобы звук «заперто» не трещал каждый кадр, пока игрок стоит на люке
    [SerializeField] private float lockedSoundCooldown = 1.2f;

    private bool opening;
    private float lockedTimer;

    private void Update()
    {
        lockedTimer -= Time.deltaTime;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryOpen(collision);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryOpen(collision);
    }

    private void TryOpen(Collision2D collision)
    {
        if (opening || !collision.gameObject.TryGetComponent(out PlayerMovement _))
        {
            return;
        }

        if (!KeyRing.Has(requiredKey))
        {
            if (lockedTimer <= 0f)
            {
                Play(lockedSound);
                lockedTimer = lockedSoundCooldown;
            }
            return;
        }

        KeyRing.Use(requiredKey);
        opening = true;
        Play(openSound);
        StartCoroutine(Open());
    }

    private IEnumerator Open()
    {
        // Сразу убираем коллизию, а картинку плавно гасим и сжимаем
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>())
        {
            c.enabled = false;
        }

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        Vector3 startScale = transform.localScale;

        for (float t = 0f; t < openDuration; t += Time.deltaTime)
        {
            float k = 1f - t / openDuration;
            transform.localScale = new Vector3(startScale.x, startScale.y * k, startScale.z);
            foreach (SpriteRenderer r in renderers)
            {
                Color c = r.color;
                c.a = k;
                r.color = c;
            }
            yield return null;
        }

        gameObject.SetActive(false);
    }

    private void Play(AudioClip clip)
    {
        if (clip != null && Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, volume);
        }
    }
}
