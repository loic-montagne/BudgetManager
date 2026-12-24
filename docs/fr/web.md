<p align="right">
  🌐 <a href="../en/web.md">English</a> | <strong>Français</strong>
</p>

# Web

[← Retour au README](../../README.fr.md)

---

## Objectif

Le projet `BudgetManager.Web` constitue la couche de présentation et le composition root de l'application.

Il utilise ASP.NET Core MVC et Razor Pages.

Il référence :

- `BudgetManager.Application` pour les cas d'utilisation et abstractions ;
- `BudgetManager.Infrastructure` pour l'enregistrement des implémentations techniques.

La couche Web ne doit pas contenir de règles métier.

---

# Authentification

L'authentification repose sur ASP.NET Core Identity.

Une fallback policy exige un utilisateur authentifié pour les endpoints qui ne déclarent pas explicitement une autre politique.

Les pages qui doivent être accessibles avant connexion utilisent `[AllowAnonymous]`.

Le pipeline HTTP exécute :

```text
UseRouting
    ↓
UseAuthentication
    ↓
UseAuthorization
```

Le cookie Identity redirige vers :

```text
/Identity/Account/Login
```

en cas d'accès non authentifié.

---

# Interface Identity scaffoldée

Les pages Identity nécessaires à BudgetManager sont scaffoldées afin de pouvoir utiliser le layout et le style de l'application tout en conservant les mécanismes ASP.NET Core Identity.

Les fonctionnalités actuellement présentes couvrent notamment :

- connexion ;
- activation du compte et confirmation de l'adresse e-mail ;
- renvoi de l'e-mail d'activation ;
- mot de passe oublié ;
- réinitialisation du mot de passe ;
- connexion avec double authentification ;
- connexion avec code de récupération ;
- profil utilisateur ;
- changement d'adresse e-mail ;
- changement de mot de passe ;
- activation et gestion d'un authenticator ;
- génération et affichage des codes de récupération ;
- désactivation et réinitialisation de la double authentification.

L'inscription libre n'est pas exposée : la création des utilisateurs est gérée par les cas d'utilisation d'administration de l'Application.

---

# Layout authentifié et anonyme

Les pages Identity utilisent le layout principal de BudgetManager.

Le layout adapte son rendu à l'état d'authentification :

- utilisateur authentifié : header, sidebar et menu applicatif ;
- utilisateur anonyme : contenu seul, sans navigation métier.

Cette séparation permet aux pages `Login`, `ForgotPassword`, `ResetPassword`, `LoginWith2fa`, etc. de conserver le thème visuel de BudgetManager sans afficher l'interface applicative réservée aux utilisateurs connectés.

Le thème clair/sombre est partagé entre l'écran de connexion et l'application grâce à la même préférence enregistrée côté navigateur.

---

# Profil et sécurité du compte

Les pages situées sous :

```text
/Identity/Account/Manage
```

permettent à l'utilisateur connecté de gérer son profil et les éléments de sécurité pris en charge par Identity.

Les règles métier d'administration des utilisateurs restent dans l'Application. Les mécanismes techniques de mot de passe et de double authentification restent confiés à ASP.NET Core Identity.

---

# User Secrets

`BudgetManager.Web` porte le `UserSecretsId` car il constitue le projet de démarrage et le composition root.

Les secrets de développement utilisés par Infrastructure sont donc associés à ce projet, notamment :

- mots de passe des utilisateurs seedés ;
- credentials SMTP.

Le `UserSecretsId` est une configuration de projet et peut être versionné. Les valeurs des secrets ne doivent jamais être ajoutées au dépôt.

---

# Génération des URLs publiques et reverse proxy

Les liens absolus envoyés par les e-mails Identity (activation du compte, réinitialisation du mot de passe et confirmation de changement d'adresse e-mail) sont générés par `IApplicationUrlBuilder`.

Cette abstraction appartient à la couche Web et évite de construire les URLs à partir du `Host` de la requête HTTP.

En environnement `Development`, `DevApplicationUrlBuilder` conserve le comportement local historique et génère les URLs à partir de la requête courante.

Dans les autres environnements, `ApplicationUrlBuilder` utilise `Application:PublicUrl`, validée au démarrage comme URI absolue HTTPS. La génération est également robuste si l'application est exposée sous un path base.

En production derrière un reverse proxy (par exemple ISPConfig sur Debian), le pipeline utilise les forwarded headers `X-Forwarded-For` et `X-Forwarded-Proto`. Seuls les proxies locaux de confiance sont déclarés dans `ForwardedHeadersOptions`, afin que l'adresse cliente utilisée notamment par le rate limiting soit correctement restaurée sans faire confiance à des en-têtes arbitraires.


---

# Activation du compte

L'inscription libre n'est pas disponible. Un compte est d'abord créé par l'administration avec un mot de passe temporaire généré côté Application.

Le lien envoyé par l'e-mail d'activation ouvre `/Identity/Account/ActivateAccount`. L'utilisateur ressaisit l'adresse e-mail enregistrée initialement par l'administrateur et choisit son propre mot de passe.

La page transmet ensuite `ActivateUserCommand` à l'Application. Un compte dont l'adresse e-mail n'est pas confirmée ne peut pas se connecter, car Identity est configuré avec `RequireConfirmedAccount` et `RequireConfirmedEmail`.

Le renvoi public de l'e-mail d'activation ne concerne que les comptes encore en attente. Le changement d'adresse e-mail d'un utilisateur déjà actif suit un flux distinct.

---

# Changement d'adresse e-mail

Le changement d'adresse e-mail est séparé en deux cas d'utilisation.

`ChangeEmailUserCommand` est réservé à l'utilisateur authentifié. Il vérifie que l'utilisateur cible est l'utilisateur courant, que l'ancienne adresse correspond bien à l'adresse actuelle et que la nouvelle adresse est valide et disponible. Il génère ensuite le token Identity utilisé pour la confirmation.

`ConfirmEmailChangeUserCommand` est utilisé par la page de confirmation accessible via le lien envoyé par e-mail. Il valide l'identifiant utilisateur, la nouvelle adresse et le token Identity, puis confirme le changement de manière atomique côté Infrastructure afin de conserver l'invariant entre l'adresse e-mail et le nom d'utilisateur.

---

# Partage d'un budget

La modale de partage permet de consulter les accès existants, de rechercher un compte confirmé par son adresse e-mail, puis de regrouper les ajouts, changements de permissions et retraits dans une seule sauvegarde. La recherche évite de révéler si un compte existe déjà dans le budget.

Le serveur vérifie la permission `Share` avant de fournir la modale ou de rechercher un destinataire. Les permissions proposées dans l'interface reflètent les permissions de l'utilisateur courant et ne remplacent pas les validations de l'Application et du Domain lors de la sauvegarde.

Les tests du contrôleur couvrent l'accès autorisé et refusé aux endpoints ainsi que la recherche du destinataire. Les tests JavaScript couvrent la recherche depuis le clavier, l'ajout sans injection HTML, le retrait réversible et la soumission des permissions.


---

# Accueil

Chaque budget suivi dispose de sa propre carte. Le nom ouvre le budget et le chevron replie ou déplie les graphiques avec une animation, en laissant toujours les totaux visibles. **Choisir mes budgets** permet de modifier le suivi avec les étoiles. Chaque choix est enregistré sur le serveur pour l’utilisateur connecté, y compris pour un budget verrouillé ou partagé en lecture seule.

Dans **Personnaliser**, les flèches déplacent les cartes sans changer l’ordre du menu latéral. Déplier le nom d’un budget pour choisir ses widgets et activer **Replier par défaut** si nécessaire. Décocher tous les widgets laisse les totaux et les informations du budget accessibles. Le chevron de la carte ne change son état que sur la page en cours.

**Enregistrer** applique tous les réglages ensemble. Ils sont propres à l’utilisateur connecté et se retrouvent sur ses autres appareils au prochain chargement. **Annuler** abandonne les changements. Si une autre session a modifié la sélection ou la disposition entre-temps, recharger la page avant de recommencer.

**Réinitialiser** puis **Enregistrer** rétablit l’ordre alphabétique, les cartes ouvertes et les deux widgets par défaut. Les budgets sans position enregistrée apparaissent en fin de liste, par ordre alphabétique. Arrêter de suivre un budget efface sa position mais conserve ses widgets et son repli pour une reprise du suivi. La suppression de l’accès efface tous ces réglages. Les anciens réglages enregistrés dans le navigateur ne sont pas importés.

- **Équilibre du budget** et **Répartition des dépenses** sont visibles par défaut. Le solde reprend les entrées moins les dépenses, selon le type choisi à la saisie. Les transferts ont un effet nul sur le solde. Sans entrée, aucun pourcentage du solde n’est affiché.
- **Répartition des entrées** présente les montants et les parts par catégorie. **Principales dépenses** classe les cinq dépenses les plus élevées. Les deux widgets de dépenses excluent les versements vers un compte d’épargne, même si le budget les comptabilise en dépenses.
- **Épargne prévisionnelle** présente les versements, les retraits, leur différence et la variation par compte. Une entrée directe sur un livret augmente l’épargne. Une dépense payée depuis ce livret la réduit. Tout virement tient compte des deux comptes, que sa saisie soit une dépense, une entrée ou un transfert. Entre deux livrets, les variations se compensent. L’épargne nette n’est jamais déduite une seconde fois du solde.

Les chiffres couvrent chaque prévisionnel en entier, sans consolidation entre scénarios ni comparaison aux dépenses réelles.

# Page du budget

Les totaux affichent les valeurs positives en vert, les valeurs négatives en rouge et les zéros dans la couleur du texte. La même convention s'applique aux totaux des budgets suivis sur l'accueil, en thème clair et sombre.

La page affiche les dépenses, les entrées et le solde du budget et de chaque catégorie repliable. Les catégories utilisent le même chevron circulaire au survol et la même animation de repli que les cartes de l’accueil. Elle présente un état vide dédié quand le budget ne contient aucune catégorie ou quand une catégorie ne contient aucune transaction.

- Les utilisateurs disposant de la permission `Edit` peuvent ajouter des catégories et des transactions dans un budget déverrouillé. La corbeille demande confirmation pour une catégorie vide. Si celle-ci contient des transactions, un message explique pourquoi le retrait est bloqué.
- Les poignées permettent de réordonner les catégories dans le budget et les transactions dans leur catégorie, par glisser-déposer ou avec les flèches du clavier. L'ordre est sauvegardé automatiquement. Un refus rétablit l'ordre précédent.
- Le menu d'une transaction propose la modification et la suppression avec confirmation dans un budget modifiable, et la consultation en lecture seule dans un budget verrouillé. Les modales de consultation et de modification affichent les dates et auteurs de création et de dernière modification.
- Pour un virement impliquant un tiers, sélectionner **Compte externe** comme second compte. Le compte enregistré reçoit l'argent pour une entrée et l'envoie pour une dépense.
- Le bloc **Opérations bancaires réalisées** apparaît sous les catégories dès qu'il existe un regroupement. Chaque ligne affiche le moyen de paiement en pastille, le ou les comptes, les transactions contributrices et le montant net signé. Les virements externes entrants figurent dans leur catégorie et dans les entrées du budget. Les virements externes sortants figurent aussi dans le bloc, qui affiche **Retrait** pour les espèces. Voir les [règles de calcul](infrastructure.md#query-services).

---

# Tests de la couche Web

Le projet `BudgetManager.Web.Tests` vérifie les comportements C# spécifiques à la présentation : contrôleurs MVC, adaptation DataTables, extensions, localisation, utilisateur courant, TagHelpers et éléments testables des PageModels Identity.

Les règles métier sont vérifiées dans Domain et Application. Les mécanismes Identity, la persistance et les parcours HTTP sont testés dans Infrastructure. Les tests Web vérifient le rendu de certaines vues Razor, la suite JavaScript couvre les scripts applicatifs et les parcours du budget sont vérifiés dans [Chromium](testing.md).
