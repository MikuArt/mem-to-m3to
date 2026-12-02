# Dépendances par option — design court

## Pourquoi
Dans Mod Manager, les mods bien faits affichent sous une option « nécessite X ». L'option est cochée automatiquement si X est installé et grisée sinon. On veut la même chose dans les mods convertis. Les dépendances se règlent donc par `.mem`, dans la fenêtre Option, et plus dans le panneau de droite.

## Approches
- **A. Option automatique (retenue)** : `Condition=COND_DLC_PRESENT` + `ConditionalDLC=...`. Mod Manager coche l'option si les mods sont présents et la grise sinon. C'est le cas des patchs de compatibilité.
- B. Option manuelle limitée (`COND_MANUAL` + `DLCRequirements`) : le joueur choisit, mais seulement si le mod est présent. Écartée : ce n'est pas le comportement vu dans Mod Manager.

## Design
- **Fenêtre Option** : nouveau champ « Mods requis ». Il affiche la liste des mods choisis et un bouton qui ouvre la `DependencyDialog` existante (recherche ME3Tweaks, page Nexus, saisie à la main).
  - Avec un nom d'option et des mods requis, l'option devient automatique (`COND_DLC_PRESENT`, `ConditionalDLC` = les dossiers séparés par `;`, tous requis). Le groupe ne s'applique pas à une option automatique : il est grisé.
  - Sans nom d'option, les mods requis s'appliquent au `.mem` de base et vont dans `requireddlc` (le mod entier est bloqué sans eux, comme aujourd'hui).
- **Panneau de droite** : la section « Dépendances » est supprimée. `requireddlc` est rempli à partir des `.mem` de base.
- **Description dans Mod Manager** : le `moddesc` reçoit, avant « Converted from: ... », une ligne pour chaque cas :
  - « Requis : Nom du mod, ... » (dépendances de la base)
  - « Patchs automatiques si installés : Nom du mod (→ nom de l'option), ... »
  Les noms lisibles viennent de la `DependencyDialog`. À défaut, on affiche le nom du dossier.
- **Données** : les mods requis sont stockés par option (clé groupe+nom, comme les images) et par fichier pour la base. Ils passent dans `InstallOption.RequiredDlc` et `ConversionOptions.RequiredDlc`. `AltDlcEntry` reçoit `ConditionalDlc`.
- Les textes sont traduits dans `Localization.cs`.

## Laissé au développeur
La mise en page exacte du champ dans la fenêtre Option (la fenêtre s'agrandit d'une ligne).
