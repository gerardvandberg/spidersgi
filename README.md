# Pràctica SGI Q1/2026

04/11/2026 · Albert Olle Sabate, Gerard van den Beerg

## Introducció

La nostra pràctica consisteix en un món virtual on es modela una petita ciutat per la qual et pots desplaçar mitjançant una espècie de ganxos, a l'estil Spider-Man (o la sèrie d'animació *Attack on Titan*).

Usar el sistema de ganxos té un cost sobre una energia limitada que l'usuari ha de recarregar cada vegada que se li acabi. Això ho aconsegueix interaccionant amb uns cilindres adjunts als canells virtuals, que ha de sacsejar perquè es recarreguin. Aquest sacsejat emet un feedback hàptic en forma de vibració quan s'està fent correctament.

## Moviment

L'usuari es pot moure de quatre maneres: caminant amb el joystick, amb els ganxos, escalant parets i girant.

### Desplaçament amb joystick

És el mode més simple: una translació sobre el pla cap on s'inclina el joystick esquerre, prenent com a referència la direcció cap a on mira l'usuari.

### Ganxos

#### Llançament

Cada mà llança el seu propi ganxo en la direcció en què apunta, i s'enganxa al primer objecte que troba. Per facilitar l'apuntat, la col·lisió es busca amb un raig gruixut (*spherecast*), que perdona petits errors de punteria.

#### Estirada cap a l'ancoratge

Un cop enganxat, el ganxo estira l'usuari cap al punt d'ancoratge. La força depèn de com de premut està el gatell, de manera que l'usuari dosifica l'estirada.

#### Balanceig en pèndol

La corda es comporta com una corda real que no es pot allargar: si l'usuari s'allunya més que la seva longitud, la corda el reté. Combinat amb la gravetat, això genera de manera natural un moviment de pèndol per sota de l'ancoratge, que es pot aprofitar per guanyar velocitat.

#### Inèrcia

En deixar anar el ganxo, l'usuari conserva la velocitat que portava i surt projectat. Dominar el moviment consisteix a triar bé on s'apunta i en quin moment es deixa anar.

### Escalada

Si l'usuari prem el *grip* mentre toca una paret, la mà hi queda fixada i el cos es mou en sentit contrari a la mà, com si s'hi enfilés. En deixar-se anar, surt amb l'impuls del braç, cosa que permet superar la part alta d'una paret. Mentre s'escala, les cordes es recullen.

### Gir

En prémer el joystick dret, la vista fa mitja volta de cop al voltant del cap de l'usuari (vegeu l'apartat següent).

## Mesures per reduir el mareig

El mareig apareix quan la vista percep un moviment que el sistema vestibular (que detecta acceleracions i girs) no percep. Com que els ganxos mouen l'usuari ràpid i en tres dimensions, és on hem posat més atenció.

### La càmera no gira mai sola

El sistema de moviment només desplaça l'usuari, mai li rota la vista: l'orientació depèn només del cap real. Les rotacions artificials contínues són de les causes de mareig més importants.

### Gir instantani

La mitja volta no és contínua: la imatge es fon a negre un instant, es fa el gir i torna a aparèixer. Així l'usuari no veu cap rotació. El gir es fa al voltant del cap perquè no es desplaci de lloc.

### Acceleracions suaus

El sistema vestibular detecta canvis de velocitat, no la velocitat en si. Per això cap canvi de moviment és brusc:

- La força del ganxo s'activa i s'apaga progressivament.
- La direcció de la força segueix l'ancoratge amb suavitat, sense canviar de cop.
- L'acceleració i la velocitat màxima estan limitades.
- En arribar a l'ancoratge, l'usuari frena gradualment en lloc d'aturar-se en sec contra la paret.
- Quan la corda es tensa, absorbeix la velocitat poc a poc.
- La gravetat canvia de manera gradual i la velocitat de caiguda està limitada.
- En xocar amb una superfície, l'usuari hi llisca en lloc de rebotar.

### Vinyeta dinàmica (*tunneling*)

Reduir el camp de visió durant el moviment redueix el mareig. Fem servir el *TunnelingVignetteController* de l'XR Interaction Toolkit, regulat segons l'acceleració, la velocitat i els girs de cap de l'usuari. La vinyeta només actua en moviment, s'obre i es tanca suaument perquè no cridi l'atenció, i mai tapa tant que impedeixi apuntar.

### Moviment previsible

Cap desplaçament comença sense una acció de l'usuari, i la força del ganxo és proporcional al gatell, de manera que l'usuari pot anticipar el que passarà. La vibració dels comandaments reforça aquesta relació causa-efecte. En l'escalada, el que es veu coincideix amb el moviment real del braç.

## Selecció

Fer servir els ganxos per moure's implica una mecànica d'energia o munició que es va gastant i que s'ha de recarregar per poder seguir llançant ganxos. Per fer-ho, l'usuari ha de seleccionar qualsevol dels cilindres dels canells i sacsejar-lo. Això comença una recàrrega i, mentre es produeix, els comandaments donen un feedback hàptic de vibració.

Aquesta mecànica també incorpora un feedback visual en forma de barra d'energia, que es va buidant a mesura que es fan servir els ganxos i que s'omple dinàmicament durant el moviment de recàrrega.

## Control

Hem implementat una interfície 3D que permet controlar certs aspectes estètics i mecànics de l'escena. D'una banda, es poden controlar els colors dels ganxos, tant el marcador de l'extrem com el color de la corda. També se'n pot ajustar la llargada, cosa que permet a l'usuari arribar a objectes més llunyans i tenir més capacitat de moviment.

També hem afegit un interruptor per modificar la mecànica de recàrrega: en activar-lo, l'energia per llançar els ganxos és il·limitada i no cal recarregar-la.

Finalment, hem afegit dos botons: un per restablir la configuració als valors per defecte i un altre que et transporta al lloc d'origen de l'escena.

## Avís de revelació

En aquesta secció descrivim els recursos que hem utilitzat per dur a terme aquesta pràctica i l'ús que n'hem fet. Els tutorials i la documentació els hem fet servir de manera orientativa per implementar cada mecànica.

| Mecànica | Recurs | Tipus |
| --- | --- | --- |
| Configuració general de RV | [How to make a VR Game in Unity 6 Under 60 minutes - Beginner tutorial](https://www.youtube.com/watch?v=ofjPCrh0ZIk&list=PLaQ0PKVloZTS2GyVag18uDJCAPtrzaC-r) | Vídeo |
| Configuració general de RV | [Introduction to VR in Unity (Valem)](https://www.youtube.com/playlist?list=PLrk7hDwk64-a_gf7mBBduQb3PEBYnG4fU) | Vídeo |
| Ganxos i balanceig | [ADVANCED GRAPPLING HOOK in 11 MINUTES - Unity Tutorial](https://www.youtube.com/watch?v=TYzZsBl3OI0) | Vídeo |
| Moviment del jugador | [CharacterController (Unity)](https://docs.unity3d.com/ScriptReference/CharacterController.html) | Documentació |
| Corda | [LineRenderer (Unity)](https://docs.unity3d.com/ScriptReference/LineRenderer.html) | Documentació |
| Escalada | [Introduction to VR in Unity - PART 9: CLIMBING (Valem)](https://www.youtube.com/watch?v=mHHYI7hzZ6M) | Vídeo |
| Vinyeta | [Tunneling Vignette Controller (XR Interaction Toolkit)](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.4/manual/tunneling-vignette-controller.html) | Documentació |
| Gir | [Snap Turn Provider (XR Interaction Toolkit)](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/snap-turn-provider.html) | Documentació |
| Selecció dels cilindres | [XR Grab Interactable (XR Interaction Toolkit)](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.5/manual/xr-grab-interactable.html) | Documentació |
| Feedback hàptic | [Simple Haptic Feedback (XR Interaction Toolkit)](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.5/manual/simple-haptic-feedback.html) | Documentació |
| Entrada dels comandaments | [Controller Input and Tracking Overview (OVRInput, Meta)](https://developers.meta.com/vr/documentation/unity/unity-ovrinput/) | Documentació |
| Entrada dels comandaments | [Actions (Unity Input System)](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.8/manual/Actions.html) | Documentació |
| Interfície 3D | [Creating UI in Unity (Brown VR Wiki)](https://www.vrwiki.cs.brown.edu/vr-development-software/unity/ui-in-unity) | Tutorial escrit |
| Interfície 3D | [Creating a slider UI in Unity (Valem)](https://www.youtube.com/watch?v=yhB921bDLYA) | Vídeo |

Addicionalment, hem fet servir models de llenguatge (LLM) com a suport per resoldre problemes (*troubleshooting*) i per trobar documentació.


