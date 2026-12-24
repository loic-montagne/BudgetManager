# Budget Manager — État d'avancement

## 1. Référence de cet état

- Date de rédaction : 9 décembre 2026
- Branche GitHub inspectée : `main`
- Commit de référence : `0e014c39a32cec7e29f5166e01988625bccfeb84`
- Titre du commit : `Add budget category selection tests`
- Date du commit : 30 septembre 2026, heure française

Ce document constitue l'état initial de migration du projet vers Codex.

Il repose sur l'inspection du dépôt GitHub et sur le contexte des travaux précédemment réalisés avec ChatGPT.

Les éventuelles modifications locales non publiées doivent être prises en compte lors de la première analyse de Codex.

Les fonctionnalités indiquées comme implémentées correspondent à l'état connu du code. Cela ne constitue pas une certification de leur bon fonctionnement ni une nouvelle exécution des tests.

## 2. Architecture et socle technique

- [x] Solution .NET 10.
- [x] Organisation en Clean Architecture.
- [x] Domain.
- [x] Application.
- [x] Infrastructure.
- [x] Web MVC et Razor Pages.
- [x] Persistence SQL Server avec Entity Framework Core.
- [x] Migrations Entity Framework Core.
- [x] Commandes et requêtes.
- [x] Handlers MediatR.
- [x] Validators FluentValidation.
- [x] Contexts et cache scoped.
- [x] Repositories et Query Services.
- [x] Gestion des erreurs métier.
- [x] Concurrence optimiste.
- [x] Infrastructure d'envoi d'e-mails.
- [x] Seeding des utilisateurs.
- [x] Intégration continue GitHub Actions.

## 3. Authentification et profil

Fonctionnalités implémentées :

- [x] Connexion et déconnexion.
- [x] Activation des comptes.
- [x] Confirmation d'adresse e-mail.
- [x] Réinitialisation du mot de passe.
- [x] Modification du mot de passe.
- [x] Modification de l'adresse e-mail.
- [x] Gestion du profil.
- [x] Gestion de la photo de profil.
- [x] Double authentification.
- [x] Gestion des préférences de langue et de thème.

## 4. Administration des utilisateurs

- [x] Liste des utilisateurs.
- [x] Recherche, tri et pagination.
- [x] Création administrative.
- [x] Modification.
- [x] Consultation des détails.
- [x] Suppression.
- [x] Gestion des rôles.
- [x] Gestion de l'état des comptes.
- [x] Processus d'activation des nouveaux utilisateurs.
- [x] Protection des règles relatives aux administrateurs.

## 5. Gestion des banques

- [x] Liste des banques.
- [x] Recherche, tri et pagination.
- [x] Création.
- [x] Modification.
- [x] Consultation des détails.
- [x] Suppression.
- [x] Gestion et validation du BIC.
- [x] Affichage du nombre de comptes associés.

## 6. Gestion des comptes bancaires

- [x] Liste des comptes.
- [x] Recherche, tri et pagination.
- [x] Création.
- [x] Modification.
- [x] Consultation des détails.
- [x] Suppression.
- [x] Fermeture d'un compte.
- [x] Confirmation de fermeture.
- [x] Association à une banque.
- [x] Gestion et validation de l'IBAN.
- [x] Case « Compte d’épargne » à la création et à la modification, avec une tirelire dans la liste des comptes. La migration `AddAccountSavingsFlag` laisse les comptes existants décochés. Ce choix ne change pas les calculs budgétaires.
- [x] Colonne « Épargne » triable entre « Nom » et « Banque ». Le filtre « Tous les types », « Comptes d’épargne » ou « Hors épargne » se combine avec les filtres par banque et par état avant la pagination.
- [x] Largeur des filtres adaptée aux libellés. Les tableaux des comptes, banques, catégories et utilisateurs conservent la page après modification ou suppression et reviennent à la dernière page disponible si nécessaire.
- [x] Filtrage par banque.
- [x] Filtrage par état.

## 7. Référentiel des catégories de budget

- [x] Liste des catégories.
- [x] Recherche, tri et pagination.
- [x] Création.
- [x] Modification.
- [x] Consultation des détails.
- [x] Suppression.
- [x] Gestion du nom et de la description.
- [x] Restrictions des opérations selon les permissions.

Les catégories du référentiel sont distinctes des associations de catégories à un budget.

## 8. Interface commune

- [x] Menu latéral.
- [x] Menu utilisateur.
- [x] Sélecteur de langue.
- [x] Gestion des thèmes.
- [x] Persistance des préférences d'interface.
- [x] Composants communs de gestion des entités.
- [x] Modales de confirmation.
- [x] Modales de formulaire.
- [x] Gestion des erreurs de validation.
- [x] Notifications.
- [x] Localisation française et anglaise.

## 9. Gestion des budgets

### 9.1. Menu latéral

- [x] Affichage des budgets accessibles à l'utilisateur.
- [x] Indicateur de verrouillage.
- [x] Suivi personnel depuis le menu et le titre du budget. Cliquer sur l’étoile vide pour suivre un budget ou sur l’étoile pleine pour arrêter de le suivre. Les deux étoiles se synchronisent sans recharger la page.
- [x] La migration `AddBudgetAccessFollowFlag` initialise les accès existants sans suivi.
- [x] Message en l'absence de budget.
- [x] Bouton de création.
- [x] Gestion de l'ouverture et de la fermeture du menu.

Le menu utilise notamment le View Component `BudgetMenuViewComponent`.

### 9.2. Création

- [x] Page de création.
- [x] Saisie du nom.
- [x] Validation des données.
- [x] Affichage des erreurs localisées.
- [x] Redirection vers le budget créé.

Le cas d'utilisation repose sur `CreateBudgetCommand`.

### 9.3. Page principale d'un budget

La page principale est située dans :

`src/BudgetManager.Web/Views/Budget/Index.cshtml`

Elle utilise le DTO du cas d'utilisation `GetBudgetByIdQuery`.

Éléments implémentés :

- [x] Titre correspondant au nom du budget.
- [x] Indicateur de verrouillage dans le titre.
- [x] Barre d'actions.
- [x] Affichage conditionnel des actions selon les permissions.
- [x] Adaptation responsive des actions.
- [x] Réduction des boutons à leurs icônes lorsque nécessaire.
- [x] Menu de débordement.
- [x] Modale générique de confirmation.
- [x] Modale générique de formulaire.
- [x] Gestion des formulaires en lecture seule.
- [x] Gestion des erreurs de validation.

Les principaux fichiers concernés sont :

- `src/BudgetManager.Web/Controllers/BudgetController.cs`
- `src/BudgetManager.Web/Views/Budget/Index.cshtml`
- `src/BudgetManager.Web/wwwroot/js/budget-actions.js`
- `src/BudgetManager.Web/wwwroot/css/budget.css`
- `tests/BudgetManager.Web.JsTests/tests/budget-actions.test.js`

### 9.4. Barre d'actions

Les actions sont organisées selon les priorités suivantes :

| Action | Priorité | État |
|---|---:|---|
| Ajouter une catégorie | 6 | Implémentée |
| Verrouiller / Déverrouiller | 5 | Implémentée |
| Partager | 4 | Implémentée |
| Renommer | 3 | Implémentée |
| Détails | 2 | Implémentée |
| Transférer la propriété | 2 | Implémentée |
| Supprimer | 1 | Implémentée |

Les actions les moins prioritaires sont déplacées dans le menu de débordement lorsque l'espace disponible devient insuffisant.

### 9.5. Verrouillage et déverrouillage

- [x] Commandes Application.
- [x] Intégration dans le contrôleur.
- [x] Boutons conditionnels.
- [x] Modale de confirmation.
- [x] Gestion des erreurs.
- [x] Tests JavaScript associés.

### 9.6. Renommage

- [x] Utilisation de `UpdateBudgetCommand`.
- [x] Chargement du formulaire par requête GET.
- [x] Enregistrement par requête POST.
- [x] Utilisation de la vue partielle `_BudgetPartial.cshtml`.
- [x] Gestion des erreurs de validation.
- [x] Tests du mécanisme générique de formulaire.

### 9.7. Consultation des détails

- [x] Chargement du formulaire de détails.
- [x] Réutilisation de `_BudgetPartial.cshtml`.
- [x] Affichage en lecture seule.
- [x] Affichage des informations d'audit.
- [x] Gestion du bouton de fermeture.

### 9.8. Suppression

- [x] Utilisation de `DeleteBudgetCommand`.
- [x] Restriction de l'action au propriétaire dans l'interface.
- [x] Modale de confirmation.
- [x] Gestion des erreurs.
- [x] Redirection vers la page d'accueil après suppression.

### 9.9. Association des catégories

Cette fonctionnalité correspond aux derniers travaux publiés avant la migration vers Codex.

- [x] Utilisation de `AssociateCategoriesCommand`.
- [x] Chargement des catégories disponibles.
- [x] Identification des catégories déjà associées.
- [x] Affichage des catégories sous forme de cases à cocher.
- [x] Désactivation des catégories déjà associées.
- [x] Sélection et désélection globale.
- [x] Gestion de l'état intermédiaire de la case de sélection globale.
- [x] Validation de la sélection.
- [x] Association multiple.
- [x] Tests JavaScript associés.

Principaux fichiers :

- `BudgetController.cs`
- `Models/Budget/BudgetCategoriesFormModel.cs`
- `Models/Budget/BudgetCategoryFormModel.cs`
- `Views/Budget/_CategoriesPartial.cshtml`
- `wwwroot/js/budget-actions.js`
- `tests/BudgetManager.Web.JsTests/tests/budget-actions.test.js`

### 9.10. Partage

État actuel :

- [x] Interface de gestion des accès dans une modale.
- [x] Recherche exacte par adresse e-mail d'un compte confirmé.
- [x] Affichage des accès et de leurs permissions.
- [x] Ajout, modification et retrait groupés des accès.
- [x] Restrictions d'interface alignées sur les permissions du Domain.
- [x] Vérification serveur de la permission `Share` pour afficher la modale et rechercher un compte.
- [x] Localisation française et anglaise.
- [x] Tests des validators, des endpoints du contrôleur et de la recherche, suppression et sauvegarde JavaScript.

- [x] Vérification de la version du budget à la sauvegarde et protection contre les doubles soumissions.
- [x] Le serveur vérifie les changements de permissions à partir des accès réels du budget.

### 9.11. Transfert de propriété

- [x] Le propriétaire peut transférer un budget, même verrouillé, à un membre confirmé ou à un autre compte confirmé trouvé par adresse e-mail.
- [x] La confirmation affiche le budget et le destinataire. Le bouton Retour conserve la sélection.
- [x] Le transfert est immédiat. L’ancien propriétaire conserve toutes les permissions d’un membre.
- [x] Si le budget a changé depuis l’ouverture du formulaire, le serveur refuse le transfert et demande de rouvrir le formulaire.

### 9.12. Affichage du contenu du budget

La page du budget est terminée pour le périmètre convenu. Sa présentation visuelle a été validée par l'utilisateur.

- [x] Récupération des catégories associées.
- [x] Tri selon leur ordre.
- [x] Affichage des catégories dans des cartes repliables avec leurs transactions.
- [x] Affichage des dépenses, des entrées et du solde du budget et de chaque catégorie.
- [x] États vides pour un budget sans catégorie et une catégorie sans transaction. Pastille de solde colorée selon le signe.
- [x] Persistance de l'ordre des transactions par catégorie et par budget. La migration initialise les positions par libellé selon un tri français, puis par identifiant. Les nouvelles transactions sont ajoutées en fin de catégorie.
- [x] Réorganisation des catégories par glisser-déposer ou avec les flèches du clavier, avec enregistrement de l’ordre.
- [x] Corbeille sur chaque catégorie d'un budget modifiable. Elle ouvre une confirmation si la catégorie est vide ou explique pourquoi le retrait est bloqué si elle contient des transactions.
- [x] Ajout d'une transaction depuis la carte de sa catégorie.
- [x] Présentation des opérations bancaires déduites des transactions, par moyen de paiement et couple de comptes, avec leur montant net signé. Les virements reçus d’un compte externe sont exclus de ce bloc.

Les actions sur les transactions sont détaillées dans la section suivante. Le [guide Web](../fr/web.md#page-du-budget) décrit l'utilisation de la page.

### 9.13. Accueil

- [x] Cartes indépendantes pour les budgets suivis, totaux visibles en mode replié et accès direct au budget.
- [x] Choix des budgets et personnalisation indépendante de chaque carte (position, repli par défaut, sélection parmi cinq widgets). Le chevron ne modifie pas les préférences.
- [x] Enregistrement explicite et atomique par utilisateur en base avec contrôle des versions. La migration `AddDashboardBudgetPreferences` ne reprend pas les anciens réglages locaux.
- [x] États sans budget, sans suivi, sans transaction et sans mouvement d’épargne.
- [x] Les [règles d’affichage et de calcul](../fr/web.md#accueil) sont documentées en français et en anglais.

## 10. Transactions

Le Domain, l'Application et l'Infrastructure contiennent déjà des éléments relatifs aux transactions.

Des tests métier, applicatifs et d'infrastructure sont également présents.

- [x] Consultation des transactions avec les informations d'audit dans les budgets verrouillés.
- [x] Modification des transactions avec les informations d'audit dans les budgets modifiables.
- [x] Virements reçus d’un compte externe ou envoyés vers un compte externe. Seul le compte interne est enregistré.
- [x] Type Transfert entre deux comptes internes, enregistré sur une seule ligne et neutre pour les totaux du budget.
- [x] Suppression des transactions après confirmation dans les budgets modifiables.
- [x] Réorganisation des transactions au sein de leur catégorie par glisser-déposer ou avec les flèches du clavier, avec enregistrement de l’ordre.

## 11. Tests

Les groupes de tests existants sont :

- [x] Domain.
- [x] Application.
- [x] Infrastructure.
- [x] Web C#.
- [x] Web JavaScript.

Les suites JavaScript comprennent notamment :

- `account-manager.test.js`
- `budget-actions.test.js`
- `entity-manager.test.js`
- `manage-profile.test.js`
- `password-requirements.test.js`
- `password-visibility.test.js`
- `phone-number.test.js`
- `sidebar.test.js`
- `simple-entity-managers.test.js`
- `site.test.js`
- `user-manager.test.js`
- `user-profile-menu.test.js`

Les derniers travaux ont porté sur les tests de sélection des catégories dans un budget.

Les taux de couverture ne sont volontairement pas figés dans ce document. Ils doivent être obtenus à partir des rapports générés pour l'état courant du code.

Aucun test n'a été exécuté lors de la rédaction initiale de ce document de migration.

## 12. Documentation

La documentation publique s’ouvre en anglais dans [README.md](../../README.md). Sa version française commence dans [README.fr.md](../../README.fr.md). Les pages techniques de `docs/en` et `docs/fr` portent les mêmes noms. Chaque page, y compris le [README des tests JavaScript](../../tests/BudgetManager.Web.JsTests/README.fr.md), propose un lien vers sa traduction. Les documents internes `AGENTS.md`, `PROJECT_CONTEXT.md` et `PROJECT_STATUS.md` restent en français.

## 13. Points d'attention connus

Ces points ne constituent pas des demandes de correction immédiate.

### Encodage HTML des catégories

L'affichage des catégories dans `Views/Budget/Index.cshtml` utilise l'encodage HTML de Razor. Un test HTTP vérifie que les noms contenant des balises s'affichent comme du texte.

### État local

L'audit initial du 9 décembre 2026 a été effectué sur `main` au commit `5338c0ef29a3c4d90e50afcaefe6ccd2afff6c64` (`Add Codex agent instructions and project context documentation`). L'espace de travail était propre et `main` était à égalité avec la référence locale `origin/main`. Le seul commit depuis la référence fonctionnelle `0e014c39` ajoutait les trois fichiers de migration. La comparaison reposait sur les références Git locales.

La documentation bilingue n'était pas présente lors de l'audit. Depuis, [architecture.md](../fr/architecture.md) et [conventions.md](../fr/conventions.md) ont été mis en cohérence avec la solution pour l'arborescence des tests, et les conventions reflètent la signature de `BudgetContext` et l'usage de SQL Server dans les tests d'intégration Infrastructure.

### Environnement lors de l'audit initial

- La CLI sélectionnait le SDK `11.0.101` et ne listait aucun SDK 10.x. Les runtimes .NET et ASP.NET Core `10.0.16` étaient présents. La compatibilité de la compilation avec le SDK sélectionné reste à vérifier.
- Visual Studio Community 2022 et 2026 étaient détectés. Node.js `24.19.0` et npm `11.17.0` répondaient. LibMan, `dotnet-ef` et ReportGenerator étaient présents sur le `PATH`.
- Le client Docker `29.7.2` répondait. La session Codex recevait un refus d'accès au moteur Docker Desktop, ce qui a empêché de vérifier le moteur et l'image SQL Server des tests. Une instance locale `MSSQLSERVER` était enregistrée, avec un état de service et une connexion applicative à vérifier.
- La restauration, la compilation, les tests, la couverture et le démarrage de l'application restent à vérifier par exécution.

## 14. Prochaines évolutions identifiées

Les prochaines évolutions fonctionnelles restent à définir avec l'utilisateur. La localisation, les tests et la documentation technique bilingue font partie de la maintenance continue du projet.

## 15. Migration vers Codex

- [x] Inspection initiale du dépôt GitHub.
- [x] Préparation des instructions permanentes.
- [x] Préparation du contexte du projet.
- [x] Préparation de l'état d'avancement initial.
- [X] Vérification des fichiers par l'utilisateur.
- [x] Ouverture du projet local dans Codex.
- [x] Analyse de l'espace de travail local par Codex.
- [x] Comparaison locale avec le commit GitHub de référence.
- [x] Inventaire des prérequis locaux et relevé des limitations d'accès.
- [x] Inspection des outils de compilation, de tests et de couverture.
- [x] Validation par l'utilisateur de l'analyse initiale.
- [ ] Vérification de la restauration, de la compilation et des tests par exécution.
- [ ] Reprise du développement.

## 16. Maintenance de ce document

Ce document doit être actualisé après chaque évolution fonctionnelle significative.

Lors d'une mise à jour :

- vérifier l'état réel du code ;
- distinguer les fonctionnalités métier des fonctionnalités Web ;
- distinguer les fonctionnalités terminées des fonctionnalités partielles ;
- indiquer les vérifications non réalisées ;
- conserver les décisions fonctionnelles importantes ;
- retirer les points d'attention résolus ;
- mettre à jour la référence Git lorsque cela est pertinent.

Ne pas considérer une fonctionnalité comme terminée uniquement parce qu'une implémentation existe.

Ne pas utiliser ce document comme substitut à l'inspection du code ou à l'historique Git.
