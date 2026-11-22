using System.Collections;
using UnityEngine;

/// <summary>
/// Cerrojo de la puerta blindada: cuando la puerta termina de cerrarse con L,
/// los volantes giran y los pasadores se deslizan hacia el marco.
/// </summary>
public class DoorBolt : MonoBehaviour
{
    [SerializeField] private DoorInteraction door;
    [SerializeField] private Transform bolts;
    [SerializeField] private Transform[] wheels;
    [SerializeField] private float boltTravel = 0.14f;
    [SerializeField] private float wheelTurns = 1f;
    [SerializeField] private float wheelDuration = 0.9f;
    [SerializeField] private float boltDuration = 0.45f;

    private Vector3 boltsStart;
    private Quaternion[] wheelsStart;
    public bool Engaged { get; private set; }

    private void Awake()
    {
        if (bolts != null) boltsStart = bolts.localPosition;
        wheelsStart = new Quaternion[wheels.Length];
        for (int i = 0; i < wheels.Length; i++) wheelsStart[i] = wheels[i].localRotation;
    }

    public void Engage()
    {
        if (!Engaged) StartCoroutine(EngageRoutine());
    }

    private IEnumerator EngageRoutine()
    {
        Engaged = true;
        while (door != null && (door.IsMoving || door.IsOpen)) yield return null;

        for (float t = 0f; t < 1f; t += Time.deltaTime / wheelDuration)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].localRotation = wheelsStart[i] * Quaternion.Euler(0f, 0f, 360f * wheelTurns * k);
            yield return null;
        }

        Vector3 end = boltsStart + Vector3.right * boltTravel;
        for (float t = 0f; t < 1f; t += Time.deltaTime / boltDuration)
        {
            if (bolts != null) bolts.localPosition = Vector3.Lerp(boltsStart, end, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (bolts != null) bolts.localPosition = end;
    }
}
