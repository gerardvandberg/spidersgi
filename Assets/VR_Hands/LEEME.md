# VR_Hands — pendiente de implementar

Las manos VR no están integradas todavía. Esta carpeta no se versiona (ver `.gitignore`);
solo este archivo queda en el repositorio como recordatorio.

## Qué hay hecho
- `Assets/SpiderControl/HandAnimation.cs`: anima una mano con los parámetros `Grip` (gatillo lateral)
  y `Pinch` (gatillo índice) de su Animator. Si cuelga de un `GrappleHand`, toma su lado, cierra el puño
  mientras la cuerda está lanzada o enganchada y empuña el arma si la mano tiene una.

## Qué falta
1. Elegir el paquete de manos y copiarlo aquí (modelo con esqueleto, animaciones default/pinch/fist,
   Animator Controller por mano).
2. Colocar cada mano como hija de `LeftHandAnchor` / `RightHandAnchor` del `Camera Rig` (prefab y escena
   `Ciudad`), conservando la rotación que traiga la raíz del prefab de la mano.
3. Añadir a cada mano un `Animator` con su controller y el componente `HandAnimation`.
4. Configurar el blend tree 2D (X = `Grip`, Y = `Pinch`):
   (0,0) default · (0,1) pinch · (1,0) fist · (1,1) fist.
5. Ajustar en el visor la posición de la mano respecto al mando y a la LaserGun.
