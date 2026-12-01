using UnityEngine;

public class ZombieCharacterControl : MonoBehaviour
{
    [SerializeField] private Transform m_target = null;
    [SerializeField] private float m_moveSpeed = 2f;
    [SerializeField] private float m_turnSpeed = 200f;
    [SerializeField] private float m_stoppingDistance = 1.2f;

    [SerializeField] private Animator m_animator = null;
    [SerializeField] private Rigidbody m_rigidBody = null;

    private float m_currentMoveSpeed = 0f;
    private readonly float m_interpolation = 10f;

    private void Awake()
    {
        if (!m_animator) { m_animator = GetComponent<Animator>(); }
        if (!m_rigidBody) { m_rigidBody = GetComponent<Rigidbody>(); }
    }

    private void FixedUpdate()
    {
        ChaseTarget();
    }

    private void ChaseTarget()
    {
        float targetSpeed = 0f;

        if (m_target != null)
        {
            Vector3 toTarget = m_target.position - transform.position;
            toTarget.y = 0f;

            float distance = toTarget.magnitude;

            if (distance > m_stoppingDistance && distance > 0.001f)
            {
                Vector3 desiredDirection = toTarget / distance;
                Quaternion desiredRotation = Quaternion.LookRotation(desiredDirection);

                Quaternion nextRotation = Quaternion.RotateTowards(
                    transform.rotation,
                    desiredRotation,
                    m_turnSpeed * Time.fixedDeltaTime
                );

                float stepDistance = Mathf.Min(m_moveSpeed * Time.fixedDeltaTime, distance - m_stoppingDistance);
                Vector3 nextPosition = transform.position + desiredDirection * stepDistance;

                if (m_rigidBody != null && !m_rigidBody.isKinematic)
                {
                    m_rigidBody.MoveRotation(nextRotation);
                    m_rigidBody.MovePosition(nextPosition);
                }
                else
                {
                    transform.rotation = nextRotation;
                    transform.position = nextPosition;
                }

                // Normalize against m_moveSpeed so MoveSpeed stays in a predictable 0..1+ range
                targetSpeed = (stepDistance / Time.fixedDeltaTime) / Mathf.Max(m_moveSpeed, 0.0001f);
            }
        }

        m_currentMoveSpeed = Mathf.Lerp(m_currentMoveSpeed, targetSpeed, Time.fixedDeltaTime * m_interpolation);

        if (m_animator != null)
        {
            m_animator.SetFloat("MoveSpeed", m_currentMoveSpeed);
        }
    }
}