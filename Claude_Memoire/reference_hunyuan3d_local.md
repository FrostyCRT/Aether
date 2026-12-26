---
name: reference-hunyuan3d-local
description: "Hunyuan3D-2 installé en local (C:\\AI\\Hunyuan3D-2) le 2026-12-19 : lancement, API, add-on Blender et pièges d'installation de ce PC"
metadata:
  node_type: memory
  type: reference
  originSessionId: 80655685-e4db-4523-80e1-833c4210ddca
  modified: 2026-12-19T12:36:56.957Z
---

Hunyuan3D-2 (image -> modèle 3D texturé) installé le 2026-12-19 dans `C:\AI\Hunyuan3D-2` (hors projet Unity).
- Lancer : `C:\AI\Hunyuan3D-2\run_server.bat` (serveur API local 127.0.0.1:8081 (8080 pris par Steam), forme 2mini-turbo + texture paint-v2-0-turbo avec déchargement CPU ajouté dans `api_server.py` pour les 12 Go de la RTX 4070 SUPER). Démarrage ~20 s, génération texturée ~21 s.
- API : POST `/generate` JSON `{image: base64, texture: true, octree_resolution, num_inference_steps, face_count, seed}` -> GLB. **Image seulement** : le texte -> 3D est désactivé dans le code (pipeline_t2i commenté).
- Add-on Blender installé et activé (`hunyuan3d_addon`, URL par défaut http://localhost:8080 : la passer à 8081).
- Pièges de ce PC : les `python.exe` des venv sont supprimés quelques secondes après création (antivirus ?) -> Python autonome copié dans `py310\` ; certificats HTTPS -> `UV_SYSTEM_CERTS=1` + `pip-system-certs` ; CUDA 12.8 plante avec MSVC 2026 -> torch cu130 + CUDA 13.4 + `/Zc:preprocessor` (`install_aether.bat`) ; `transformers==4.49.0`, `diffusers==0.32.2`.
- Autres outils du même chantier : dream-loop installé dans `~/.claude/skills/dream-loop` (demande une image cible ou un générateur d'images) ; UniRig installé dans `C:\AI\UniRig` (Python autonome `py311`, flash_attn remplacé par l'attention PyTorch dans le code, `install_aether.bat`) - pas encore testé sur un modèle ; blender-skills : 28 compétences dans `~/.claude/skills`.

Voir aussi [[feedback-no-procedural-humanoids]].

- Pipeline d'objets de décor : `aether/t2i.py` (images) -> `aether/gen_magic.py <img...>` (GLB, serveur lancé) -> `Blender/hq/process_props.py` du projet. Une forme en anneau (margelle) peut sortir vide (IndexError volume_decoder) : essayer une autre image.
