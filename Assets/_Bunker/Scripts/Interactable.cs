using UnityEngine;

/// <summary>Base para objetos que se usan mirándolos y pulsando E (botón, cofre, objetos recogibles).</summary>
public enum InteractAnim { Presionar, Recoger, Ninguna }

public abstract class Interactable : MonoBehaviour
{
    public abstract string Prompt { get; }
    public virtual bool CanInteract => true;
    /// <summary>Animación que hace el personaje al usar este objeto.</summary>
    public virtual InteractAnim Anim => InteractAnim.Presionar;
    public abstract void Interact(PlayerInteractor player);
}
