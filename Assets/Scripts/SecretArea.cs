using UnityEngine;
using UnityEngine.Tilemaps;

// Секретная комната: фальшивая стена (тайлмап без коллайдера) становится
// полупрозрачной, пока игрок внутри. При первом входе играет звук находки.
[RequireComponent(typeof(Collider2D))]
public class SecretArea : MonoBehaviour
{
    [SerializeField] private Tilemap fakeWall;
    [SerializeField, Range(0f, 1f)] private float hiddenAlpha = 0.2f;
    [SerializeField] private float fadeSpeed = 3f;
    [SerializeField] private AudioClip discoverSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    // Что показать при первом обнаружении (например, надпись SECRET!)
    [SerializeField] private GameObject revealOnDiscover;

    private bool playerInside;
    private bool discovered;

    private void Start()
    {
        if (revealOnDiscover != null)
        {
            revealOnDiscover.SetActive(false);
        }
    }

    private void Update()
    {
        if (fakeWall == null)
        {
            return;
        }

        Color c = fakeWall.color;
        c.a = Mathf.MoveTowards(c.a, playerInside ? hiddenAlpha : 1f, fadeSpeed * Time.deltaTime);
        fakeWall.color = c;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.TryGetComponent(out PlayerMovement _))
        {
            return;
        }

        playerInside = true;

        if (!discovered)
        {
            discovered = true;
            if (discoverSound != null && Camera.main != null)
            {
                AudioSource.PlayClipAtPoint(discoverSound, Camera.main.transform.position, volume);
            }
            if (revealOnDiscover != null)
            {
                revealOnDiscover.SetActive(true);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out PlayerMovement _))
        {
            playerInside = false;
        }
    }
}
