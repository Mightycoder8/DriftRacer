using UnityEngine;

public class CarMovement : MonoBehaviour
{
    private Rigidbody2D rb;
    public float acceleration = 15f;
    public float maxSpeed = 12f;
    private float moveInput;
    private float steerInput;


    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float turnSpeed = 180f;
    [SerializeField] private float minTurnSpeed = 0.5f;


    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        moveInput = Input.GetAxis("Vertical");
        steerInput = Input.GetAxis("Horizontal");
    }


    void FixedUpdate()
    {
        Vector3 currentVeloctiy = acceleration*transform.up*moveInput;
        rb.AddForce(currentVeloctiy);

        if(rb.linearVelocity.magnitude>maxSpeed)
        {
            rb.linearVelocity = Vector2.ClampMagnitude(rb.linearVelocity,maxSpeed);
        }

        float forwardSpeed = Vector2.Dot(currentVeloctiy,transform.up);
        float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed)/5f);

        float direction = forwardSpeed>=0? 1:-1;

        float turn = -steerInput* turnSpeed *direction* speedFactor*Time.fixedDeltaTime;
        rb.MoveRotation(rb.rotation+turn);


    }
}
