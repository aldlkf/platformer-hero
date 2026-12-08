using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    private Rigidbody2D rb;
    private BoxCollider2D coll;
    private SpriteRenderer sprite;
    private Animator anim;
    private PlayerLife life;

    [SerializeField] private LayerMask jumpableGround;

    private float dirX = 0f;
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float jumpForce = 14f;

    // Coyote time: можно прыгнуть сразу после схода с края платформы
    [SerializeField] private float coyoteTime = 0.1f;
    // Jump buffer: нажатие прыжка чуть раньше приземления не «теряется»
    [SerializeField] private float jumpBufferTime = 0.1f;
    // Во сколько раз гасим скорость, если кнопку прыжка отпустили раньше (прыжок переменной высоты)
    [SerializeField, Range(0.1f, 1f)] private float jumpCutMultiplier = 0.5f;

    [Header("Crouch (Shift)")]
    // Во сколько раз уменьшается рост персонажа (и коллайдер вместе с ним) при приседании
    [SerializeField, Range(0.3f, 1f)] private float crouchHeightScale = 0.5f;
    [SerializeField, Range(0.1f, 1f)] private float crouchSpeedMultiplier = 0.5f;

    [Header("Ladder")]
    [SerializeField] private float climbSpeed = 5f;
    // Пока висим на лестнице, по горизонтали двигаемся медленнее
    [SerializeField, Range(0f, 1f)] private float climbHorizontalMultiplier = 0.5f;
    [SerializeField] private AudioSource climbSoundEffect;
    [SerializeField] private float climbStepInterval = 0.28f;

    private float coyoteCounter;
    private float jumpBufferCounter;

    private bool isCrouching;
    private float standingScaleY;
    // Расстояние от pivot до «ног» (низа коллайдера) в стоячем положении
    private float feetOffset;

    // Лестница, в триггере которой сейчас стоит игрок
    private Ladder currentLadder;
    private bool isClimbing;
    private float defaultGravity;
    private float climbStepTimer;

    private enum MovementState { idle, running, jumping, falling }

    [SerializeField] private AudioSource jumpSoundEffect;

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        coll = GetComponent<BoxCollider2D>();
        sprite = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        life = GetComponent<PlayerLife>();

        defaultGravity = rb.gravityScale;
        standingScaleY = transform.localScale.y;
        feetOffset = -(coll.offset.y - coll.size.y / 2f) * standingScaleY;
    }

    private void Update()
    {
        // Не реагируем на ввод после смерти и во время паузы
        if (Time.timeScale == 0f || (life != null && life.IsDead))
        {
            return;
        }

        dirX = Input.GetAxisRaw("Horizontal");

        UpdateCrouch();

        if (UpdateClimbing())
        {
            UpdateAnimationState();
            return;
        }

        float speed = isCrouching ? moveSpeed * crouchSpeedMultiplier : moveSpeed;
        rb.velocity = new Vector2(dirX * speed, rb.velocity.y);

        bool grounded = IsGrounded() && rb.velocity.y < 0.1f;
        coyoteCounter = grounded ? coyoteTime : coyoteCounter - Time.deltaTime;
        jumpBufferCounter = Input.GetButtonDown("Jump") ? jumpBufferTime : jumpBufferCounter - Time.deltaTime;

        // Из приседа не прыгаем: иначе можно «выпрыгнуть» сквозь низкий потолок
        if (jumpBufferCounter > 0f && coyoteCounter > 0f && !isCrouching)
        {
            jumpSoundEffect.Play();
            rb.velocity = new Vector2(rb.velocity.x, jumpForce);
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
        }

        if (Input.GetButtonUp("Jump") && rb.velocity.y > 0f)
        {
            rb.velocity = new Vector2(rb.velocity.x, rb.velocity.y * jumpCutMultiplier);
        }

        UpdateAnimationState();
    }

    // ---------- Приседание ----------

    private void UpdateCrouch()
    {
        bool wantsCrouch = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && !isClimbing;

        if (wantsCrouch && !isCrouching)
        {
            SetCrouch(true);
        }
        // Встаём, только если над головой есть место (в узком проходе остаёмся присевшими)
        else if (!wantsCrouch && isCrouching && HasHeadroom())
        {
            SetCrouch(false);
        }
    }

    private void SetCrouch(bool crouch)
    {
        isCrouching = crouch;

        // Масштаб меняется относительно pivot, поэтому сдвигаем персонажа, чтобы ноги остались на месте
        float scaleY = crouch ? standingScaleY * crouchHeightScale : standingScaleY;
        float shift = feetOffset * (1f - crouchHeightScale);

        Vector3 scale = transform.localScale;
        transform.localScale = new Vector3(scale.x, scaleY, scale.z);
        transform.position += Vector3.down * (crouch ? shift : -shift);
    }

    private bool HasHeadroom()
    {
        Bounds b = coll.bounds;
        float standingHeight = b.size.y / crouchHeightScale;
        Vector2 center = new Vector2(b.center.x, b.min.y + standingHeight / 2f + 0.05f);
        Vector2 size = new Vector2(b.size.x * 0.9f, standingHeight - 0.1f);
        return Physics2D.OverlapBox(center, size, 0f, jumpableGround) == null;
    }

    // ---------- Лестница ----------

    // Вызываются из Ladder при входе/выходе из триггера лестницы
    public void EnterLadder(Ladder ladder)
    {
        currentLadder = ladder;
    }

    public void ExitLadder(Ladder ladder)
    {
        if (currentLadder == ladder)
        {
            currentLadder = null;
            StopClimbing();
        }
    }

    private float FeetY => coll.bounds.min.y;

    // Возвращает true, если в этом кадре персонаж висит на лестнице
    private bool UpdateClimbing()
    {
        if (currentLadder == null)
        {
            return false;
        }

        // Зажатый Space (или W / стрелка вверх) — подъём, S (или стрелка вниз) — спуск
        float climbInput = 0f;
        if (Input.GetButton("Jump") || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
        {
            climbInput += 1f;
        }
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
        {
            climbInput -= 1f;
        }

        if (!isClimbing)
        {
            // Хватаемся, только если лестница продолжается в нужную сторону:
            // на верхней площадке Space остаётся обычным прыжком, внизу S не «упирается» в пол
            bool ladderAbove = currentLadder.Top - FeetY > 0.2f;
            bool ladderBelow = FeetY - currentLadder.Bottom > 0.2f;
            bool wantsUp = climbInput > 0f && ladderAbove;
            bool wantsDown = climbInput < 0f && ladderBelow;

            if (!wantsUp && !wantsDown)
            {
                return false;
            }
            if (isCrouching && !HasHeadroom())
            {
                return false;
            }
            StartClimbing();
        }

        // Спустились до земли — отпускаем лестницу
        if (climbInput < 0f && FeetY - currentLadder.Bottom <= 0.05f)
        {
            StopClimbing();
            return false;
        }

        float vertical = climbInput * climbSpeed;
        // Наверху останавливаемся ровно на уровне площадки, чтобы с неё можно было сойти в сторону
        if (vertical > 0f && FeetY >= currentLadder.Top - 0.02f)
        {
            vertical = 0f;
        }

        rb.velocity = new Vector2(dirX * moveSpeed * climbHorizontalMultiplier, vertical);
        PlayClimbSteps(vertical != 0f);
        return true;
    }

    private void StartClimbing()
    {
        if (isCrouching)
        {
            SetCrouch(false);
        }

        isClimbing = true;
        rb.gravityScale = 0f;
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;

        // Встаём по центру лестницы: так персонаж не цепляется за край уступа
        Vector3 p = transform.position;
        transform.position = new Vector3(currentLadder.CenterX, p.y, p.z);
    }

    private void StopClimbing()
    {
        if (!isClimbing)
        {
            return;
        }

        isClimbing = false;
        rb.gravityScale = defaultGravity;
    }

    private void PlayClimbSteps(bool moving)
    {
        if (!moving || climbSoundEffect == null)
        {
            climbStepTimer = 0f;
            return;
        }

        climbStepTimer -= Time.deltaTime;
        if (climbStepTimer <= 0f)
        {
            climbSoundEffect.Play();
            climbStepTimer = climbStepInterval;
        }
    }

    // ---------- Анимация ----------

    private void UpdateAnimationState()
    {
        MovementState state;

        if (dirX > 0f)
        {
            state = MovementState.running;
            sprite.flipX = false;
        }
        else if (dirX < 0f)
        {
            state = MovementState.running;
            sprite.flipX = true;
        }
        else
        {
            state = MovementState.idle;
        }

        if (isClimbing)
        {
            // На лестнице «перебираем ногами» анимацией бега, пока двигаемся
            state = Mathf.Abs(rb.velocity.y) > .1f ? MovementState.running : MovementState.idle;
        }
        else if (rb.velocity.y > .1f)
        {
            state = MovementState.jumping;
        }
        else if (rb.velocity.y < -.1f)
        {
            state = MovementState.falling;
        }

        anim.SetInteger("state", (int)state);
    }

    private bool IsGrounded()
    {
        return Physics2D.BoxCast(coll.bounds.center, coll.bounds.size, 0f, Vector2.down, .1f, jumpableGround);
    }
}
