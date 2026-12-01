using UnityEngine;

// Vista que toma el control mientras esta abierta (inspeccionar un objeto, leer una nota):
// el jugador no se mueve, el raton se le pasa a la vista y E o Esc la cierran.
public interface IModalView
{
    void ModalLook(Vector2 mouseDelta);
    void Close();
}
