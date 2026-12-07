using UnityEngine;

public class PlayerDiving : MonoBehaviour
{
    private Rigidbody2D rb;
    private float defaultGravity;
    private Player playerScript;

    [Header("Diving Settings")]
    public float swimSpeed = 5f;
    public float waterGravity = 0f; // Dibuat 0 agar melayang/tidak jatuh terus saat di air
    
    [HideInInspector]
    public bool isDiving = false;

    private Vector2 swimInput;
    private bool hasCachedDefaultGravity = false;

    private void Awake()
    {
        CacheComponents();
    }

    private void CacheComponents()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (playerScript == null) playerScript = GetComponent<Player>();
        if (rb != null && !hasCachedDefaultGravity)
        {
            defaultGravity = rb.gravityScale;
            hasCachedDefaultGravity = true;
        }
    }

    private void Start()
    {
        CacheComponents();

        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (!isDiving && sceneName.IndexOf("Laut", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            StartDiving();
        }
    }

    private void Update()
    {
        CacheComponents();
        if (!isDiving || rb == null) return;

        if (playerScript != null && playerScript.isMovementLocked)
        {
            swimInput = Vector2.zero;
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float moveX = Input.GetAxisRaw("Horizontal");
        float moveY = Input.GetAxisRaw("Vertical");
        float keyboardMoveX = GetKeyboardAxis(KeyCode.A, KeyCode.D, KeyCode.LeftArrow, KeyCode.RightArrow);
        float keyboardMoveY = GetKeyboardAxis(KeyCode.S, KeyCode.W, KeyCode.DownArrow, KeyCode.UpArrow);
        if (keyboardMoveX != 0f) moveX = keyboardMoveX;
        if (keyboardMoveY != 0f) moveY = keyboardMoveY;
        swimInput = new Vector2(moveX, moveY);
        if (swimInput.sqrMagnitude > 1f) swimInput.Normalize();

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.linearVelocity = swimInput * swimSpeed;
    }

    private static float GetKeyboardAxis(KeyCode negativeKey, KeyCode positiveKey, KeyCode negativeArrow, KeyCode positiveArrow)
    {
        float value = 0f;
        if (Input.GetKey(negativeKey) || Input.GetKey(negativeArrow)) value -= 1f;
        if (Input.GetKey(positiveKey) || Input.GetKey(positiveArrow)) value += 1f;
        return value;
    }

    private void FixedUpdate()
    {
        if (!isDiving || rb == null) return;
        if (playerScript != null && playerScript.isMovementLocked)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.linearVelocity = swimInput * swimSpeed;
    }

    public void StartDiving()
    {
        CacheComponents();
        if (isDiving) return;

        isDiving = true;
        if (rb != null)
        {
            rb.gravityScale = waterGravity;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
        
        if (playerScript != null)
        {
            playerScript.StartSwimming();
        }

        Debug.Log("Player masuk ke air: Mode Berenang Aktif");
    }

    public void StopDiving()
    {
        CacheComponents();
        if (!isDiving) return;

        isDiving = false;
        swimInput = Vector2.zero;
        if (rb != null && hasCachedDefaultGravity) rb.gravityScale = defaultGravity;
        
        if (playerScript != null)
        {
            playerScript.StopSwimming();
        }

        Debug.Log("Player naik ke darat: Mode Berjalan Aktif");
    }
}