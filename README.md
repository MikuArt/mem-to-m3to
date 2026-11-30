# MEM → M3TO Converter (Mass Effect Legendary Edition)

Convertit des mods de textures **.mem** (MassEffectModder) en mods **M3TO** (Texture Override de ME3Tweaks Mod Manager) pour Mass Effect 1, 2 ou 3 Legendary Edition.

## Télécharger

Prends le `.zip` de la dernière version dans l'onglet **Releases**, décompresse-le n'importe où et lance `MemToM3TO.exe`. Il n'y a rien d'autre à installer.

## Utilisation

![Capture](docs/capture.png)

L'interface est disponible en français, anglais, allemand, espagnol, italien, polonais et russe. Elle prend la langue de Windows au premier lancement ; le sélecteur en haut à droite permet de la changer, et le choix est mémorisé.

1. Choisis le jeu (LE1, LE2 ou LE3). Il est présélectionné automatiquement d'après le premier .mem ajouté.
2. Ajoute un ou plusieurs fichiers `.mem`, ou des archives `.zip` qui en contiennent (bouton ou glisser-déposer). Les `.mem` d'un zip sont extraits dans un dossier temporaire, effacé à la fermeture de l'appli. L'ordre compte : en cas de conflit, le dernier fichier gagne, comme lors d'une installation MEM.
3. Indique le dossier d'installation de **Mass Effect Legendary Edition** (détecté automatiquement si possible). Le jeu doit être installé : les textures d'origine y sont lues.
4. Le nom du mod reprend automatiquement celui du premier fichier ajouté (le .zip ou le .mem) ; tu peux le modifier, et ton nom est alors conservé. Choisis le dossier de sortie, puis clique sur **Convertir en M3TO**.

## Résultat

```
<Nom du mod>\
  moddesc.ini                      (cmmver 9.2)
  DLC_MOD_<Nom>\
    CookedPCConsole\
      TextureOverride-<Nom>.m3to   (manifeste JSON)
      TO_<Nom>_01.pcc ...          (paquets contenant les textures)
      Mount.dlc / TLK / Coalesced  (fichiers DLC minimaux)
```

Si la case « Créer un .zip » est cochée (par défaut), le mod est aussi compressé en `<Nom du mod>.zip` à côté du dossier. Pour l'installer, glisse ce .zip (ou le dossier) dans **ME3Tweaks Mod Manager 9.2 ou plus récent**. Le Mod Manager compile les textures au moment de l'installation.

## Fonctionnement

- Le .mem identifie chaque texture par son CRC. La table de textures vanilla de MassEffectModder (`mele1/2/3map.bin`) donne les paquets et exports du jeu qui contiennent cette texture.
- Chaque texture d'origine est copiée dans un paquet `TO_*.pcc` (même chemin complet), puis ses données sont remplacées par celles du .mem.
- Les textures absentes du jeu vanilla appartiennent à d'autres mods (mods dépendants) : elles sont recherchées dans les mods DLC installés dans le jeu (hors DLC officiels), en calculant le CRC de chaque texture comme MassEffectModder. Les mods visés doivent donc être installés avant la conversion. Celles qui restent introuvables, et les textures vidéo (Bink), sont ignorées et listées dans le journal.

## Compiler

Il faut le SDK .NET 10. LegendaryExplorerCore est inclus comme sous-module Git :

```bash
git clone --recurse-submodules <url du dépôt>
```

```bash
dotnet publish MemToM3TO -c Release -o App
```

Version autonome (sans runtime .NET à installer), celle des Releases :

```bash
dotnet publish MemToM3TO -c Release --self-contained true -o publish/MemToM3TO
```

## Licence

GPL-3.0 (voir `LICENSE`), comme LegendaryExplorerCore et ME3TweaksCore dont ce projet réutilise du code et des fichiers.

## Crédits

- [LegendaryExplorerCore](https://github.com/ME3Tweaks/LegendaryExplorer) (dans `external/`) pour la lecture et l'écriture des paquets.
- Tables de textures et format .mem : [MassEffectModder](https://github.com/MassEffectModder/MassEffectModder) (GPL v2, voir `MemToM3TO/Resources/MassEffectModder-COPYING.txt`).
- Format M3TO et fichiers modèles du Starter Kit : [ME3TweaksCore](https://github.com/ME3Tweaks/ME3TweaksCore).
