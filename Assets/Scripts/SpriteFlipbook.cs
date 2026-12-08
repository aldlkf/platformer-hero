using UnityEngine;

// Простейшая покадровая анимация без Animator: по кругу меняет спрайт.
// Используется для лавы и NPC в секретной комнате.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteFlipbook : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float framesPerSecond = 8f;
    [SerializeField] private bool randomStartFrame = true;

    private SpriteRenderer sr;
    private float timeOffset;

    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (randomStartFrame && frames != null && frames.Length > 0)
        {
            timeOffset = Random.Range(0, frames.Length) / framesPerSecond;
        }
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0)
        {
            return;
        }

        int index = (int)((Time.time + timeOffset) * framesPerSecond) % frames.Length;
        sr.sprite = frames[index];
    }
}
