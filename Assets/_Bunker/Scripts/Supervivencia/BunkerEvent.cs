using UnityEngine;

/// <summary>Base de las emergencias del búnker.</summary>
public abstract class BunkerEvent : MonoBehaviour
{
    [SerializeField] private int maxPerGame = 99;
    [SerializeField] private int minPerGame = 0;
    [SerializeField] private int firstDay = 2;
    [SerializeField] private int lastDay = 99;
    [SerializeField] private float weight = 1f;

    public abstract string Title { get; }
    /// <summary>Texto corto del objetivo mientras el evento está activo.</summary>
    public virtual string Objective => Title;
    public bool Active { get; private set; }
    public int Occurrences { get; private set; }

    public virtual bool CanOccur(int day, int totalDays) => Occurrences < maxPerGame && day >= firstDay && day <= lastDay;
    public virtual float Weight(int day) => weight;

    /// <summary>Garantiza el mínimo por partida cuando quedan pocos días.</summary>
    public bool MustOccurNow(int day, int totalDays)
    {
        int missing = minPerGame - Occurrences;
        int daysLeft = totalDays - day;
        return missing > 0 && missing >= daysLeft;
    }

    public void Trigger()
    {
        if (Active) return;
        Active = true;
        Occurrences++;
        BunkerStateManager.Instance?.Notify("EMERGENCIA · " + Title, 5f);
        OnBegin();
    }

    protected void Resolve(bool success)
    {
        if (!Active) return;
        Active = false;
        if (success && SurvivalDirector.Instance != null) SurvivalDirector.Instance.EventsResolved++;
        OnEnd(success);
    }

    protected abstract void OnBegin();
    protected virtual void OnEnd(bool success) { }

    protected static SurvivalStats PlayerStats => SurvivalDirector.Instance != null ? SurvivalDirector.Instance.Actions.GetComponent<SurvivalStats>() : null;
    protected static float DeltaHours => SurvivalClock.Instance != null ? SurvivalClock.Instance.DeltaHours : 0f;
}
