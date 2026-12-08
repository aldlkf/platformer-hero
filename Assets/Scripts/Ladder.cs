using UnityEngine;

// «она лестницы: триггер сообщает игроку, что по нему можно лезть.
// ѕодъЄм Ч зажатый Space (или W / стрелка вверх), спуск Ч S (или стрелка вниз).
// ¬ерх триггера Ч уровень выхода с лестницы (площадка, на которую игрок сходит).
[RequireComponent(typeof(BoxCollider2D))]
public class Ladder : MonoBehaviour
{
    private BoxCollider2D area;

    public float CenterX => Area.bounds.center.x;
    public float Top => Area.bounds.max.y;
    public float Bottom => Area.bounds.min.y;

    private BoxCollider2D Area => area != null ? area : area = GetComponent<BoxCollider2D>();

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out PlayerMovement player))
        {
            player.EnterLadder(this);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out PlayerMovement player))
        {
            player.ExitLadder(this);
        }
    }
}
