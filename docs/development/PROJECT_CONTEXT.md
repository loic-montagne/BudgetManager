# Budget Manager — Contexte du projet

## 1. Présentation

Budget Manager est une application personnelle de gestion de budget.

Le projet est développé par Loïc Montagne, développeur C#/.NET.

Il constitue à la fois :

- une application destinée à répondre à des besoins réels de gestion budgétaire ;
- un projet d'approfondissement de la Clean Architecture ;
- un projet d'approfondissement du Domain-Driven Design ;
- un environnement d'expérimentation des bonnes pratiques de développement et de tests.

L'objectif n'est pas d'appliquer systématiquement tous les patterns associés à ces approches, mais de trouver un équilibre entre rigueur architecturale, simplicité et maintenabilité.

## 2. Dépôt et environnement de développement

- Dépôt GitHub : https://github.com/loic-montagne/BudgetManager
- Branche principale : `main`
- Répertoire local habituel : `C:\Sources\budget-manager`
- Système de développement : Windows
- Environnement de développement principal : Visual Studio
- Assistant de développement : Codex

Le développement était précédemment réalisé avec l'assistance de ChatGPT, principalement à partir du dépôt GitHub et de fichiers locaux transmis lors des échanges.

La migration vers Codex vise à permettre une collaboration directe sur l'espace de travail local, tout en conservant la méthodologie et les exigences définies précédemment.

## 3. Technologies principales

### Backend

- C#
- .NET 10
- ASP.NET Core MVC
- Razor Pages
- ASP.NET Core Identity
- Entity Framework Core
- SQL Server
- MediatR
- FluentValidation

### Frontend

- Razor
- HTML
- CSS
- SCSS
- JavaScript
- jQuery
- Bootstrap
- DataTables
- Font Awesome

Le projet privilégie les mécanismes frontend existants et ne repose pas sur une architecture SPA.

### E-mails

- MailKit
- MimeKit
- Templates HTML et texte embarqués

### Tests

- xUnit
- NSubstitute
- Vitest
- jsdom
- Docker pour les tests d'infrastructure
- SQL Server pour les tests d'intégration concernés

Consulter `Directory.Packages.props` pour les versions NuGet et `package.json` et `package-lock.json` pour les dépendances JavaScript. Le fichier `global.json` sélectionne Microsoft.Testing.Platform comme lanceur de tests. Il ne fixe pas de version du SDK.

## 4. Organisation de la solution

La solution `BudgetManager.sln` contient quatre projets applicatifs :

- `src/BudgetManager.Domain`
- `src/BudgetManager.Application`
- `src/BudgetManager.Infrastructure`
- `src/BudgetManager.Web`

Les quatre projets de tests .NET sont :

- `tests/BudgetManager.Domain.Tests`
- `tests/BudgetManager.Application.Tests`
- `tests/BudgetManager.Infrastructure.Tests`
- `tests/BudgetManager.Web.Tests`

La suite JavaScript `tests/BudgetManager.Web.JsTests` est un projet npm, représenté par un dossier dans la solution.

Le répertoire `tools` contient les scripts de préparation, de restauration, de nettoyage, de compression et de tests de la solution.

## 5. Architecture

### Domain

Le Domain contient les concepts métier, les agrégats, les entités, les objets valeur, les énumérations et les exceptions métier.

Il garantit les invariants indépendamment des autres couches.

### Application

L'Application contient les cas d'utilisation organisés par fonctionnalité.

Elle s'appuie notamment sur :

- des commandes ;
- des requêtes ;
- des handlers ;
- des validators ;
- des DTO ;
- des Contexts ;
- des abstractions de persistence et de services techniques.

### Infrastructure

L'Infrastructure implémente les abstractions techniques de l'Application.

Elle prend notamment en charge :

- la persistence Entity Framework Core ;
- les repositories ;
- les Query Services ;
- les configurations et migrations ;
- les services Identity ;
- l'envoi d'e-mails ;
- le seeding ;
- certains services techniques de localisation.

### Web

La couche Web contient :

- les contrôleurs MVC ;
- les vues Razor ;
- les vues partielles ;
- les modèles de présentation ;
- les View Components ;
- les pages Identity personnalisées ;
- les ressources de localisation ;
- les scripts JavaScript ;
- les feuilles de styles.

Elle constitue également le composition root de l'application.

## 6. Concepts fonctionnels

Les principaux concepts métier du projet sont :

- les utilisateurs ;
- les banques ;
- les comptes bancaires ;
- les budgets ;
- les catégories de budget ;
- les associations entre budgets et catégories ;
- les transactions ;
- les accès et permissions associés aux budgets.

La présence d'un concept dans le Domain ou l'Application ne signifie pas nécessairement que son interface utilisateur est terminée.

Consulter `PROJECT_STATUS.md` pour connaître l'état d'avancement fonctionnel.

## 7. Gestion des budgets

Un budget possède notamment un nom, un propriétaire, des catégories associées et des permissions d'accès.

Le suivi est une préférence personnelle enregistrée sur la ligne d’accès de l’utilisateur (`BudgetAccess.IsFollowed`). Le propriétaire et les lecteurs peuvent la modifier même lorsque le budget est verrouillé. La mise à jour vérifie le droit de consultation et ne modifie ni la date de modification ni la version du budget. La suppression de l’accès efface la préférence.

L’accueil utilise `GetDashboardQuery`. Une projection dédiée récupère les transactions des budgets suivis et vérifie le droit de consultation dans la requête SQL. `BudgetSummary` calcule les indicateurs de chaque scénario. La table `DashboardBudgetPreferences` conserve l’ordre, les widgets et le repli par défaut pour chaque couple utilisateur et budget. La commande `UpdateDashboardPreferencesCommand` enregistre toutes les cartes ensemble avec une vérification des versions. Le chevron reste temporaire. L’arrêt du suivi efface uniquement la position, la suppression de l’accès efface la ligne.

Les principales opérations prévues par le modèle métier concernent :

- la création ;
- le renommage ;
- la suppression ;
- le verrouillage ;
- le déverrouillage ;
- l'association de catégories ;
- la dissociation de catégories ;
- la réorganisation des catégories ;
- la gestion des accès ;
- la gestion des transactions.

Les catégories sont issues d'un référentiel distinct des budgets.

Une catégorie associée à un budget possède un ordre permettant de définir sa position dans ce budget.

Les transactions ont un ordre d'affichage propre à chaque catégorie et à chaque budget. La [page du budget](../fr/web.md#page-du-budget) affiche les totaux, les cartes de catégorie et le récapitulatif des opérations bancaires calculées.

Le modèle métier gère également les notions de dépenses, de recettes et de solde.

Les règles exactes d'autorisation et de modification doivent être vérifiées dans le Domain et les cas d'utilisation Application correspondants.

Ne pas déduire une règle métier uniquement de la présence ou de l'absence d'un bouton dans l'interface.

## 8. Authentification et utilisateurs

L'application utilise ASP.NET Core Identity avec des pages personnalisées.

Les fonctionnalités comprennent notamment :

- l'authentification ;
- l'activation des comptes ;
- la confirmation d'adresse e-mail ;
- la réinitialisation du mot de passe ;
- le changement d'adresse e-mail ;
- la gestion du profil ;
- la double authentification ;
- la gestion administrative des utilisateurs.

La création administrative d'un utilisateur et l'activation de son compte sont des opérations distinctes.

Les durées de vie des tokens d'activation, de changement d'adresse e-mail et de réinitialisation du mot de passe sont gérées séparément.

Le projet doit notamment préserver la possibilité d'administrer l'application en maintenant au moins un administrateur actif, conformément aux règles existantes.

Les paramètres exacts et les règles de sécurité doivent être vérifiés dans le code et la configuration.

## 9. Interface utilisateur

L'application utilise une interface commune comprenant notamment :

- un menu latéral ;
- un menu utilisateur ;
- un sélecteur de langue ;
- la gestion du thème ;
- une liste des budgets accessibles ;
- des composants de gestion d'entités ;
- des modales de consultation, de modification et de confirmation ;
- des messages de notification ;
- des tableaux avec recherche, tri, pagination et filtres lorsque cela est pertinent.

Les comportements communs sont mutualisés autant que possible.

Les scripts de gestion des entités existants doivent être étudiés avant de développer un nouveau mécanisme de gestion d'entité.

## 10. Localisation et thèmes

L'application prend en charge le français et l'anglais.

Les ressources de localisation sont réparties selon les conventions ASP.NET Core utilisées dans le projet.

Les erreurs métier sont également localisées.

L'application prend en charge les thèmes clair, sombre et système.

Les mécanismes existants de persistance des préférences utilisateur doivent être préservés.

Les dates sont conservées en UTC dans la persistence. Leur conversion pour l'affichage est centralisée dans les services de localisation prévus à cet effet.

## 11. Décisions architecturales structurantes

Les décisions suivantes ont été adoptées au cours du développement :

- le Domain reste la source de vérité des règles métier ;
- les validators peuvent vérifier des préconditions nécessitant un accès à la persistence ;
- les validators ne remplacent jamais les invariants métier ;
- les validators sont exécutés séquentiellement ;
- les Contexts évitent les chargements multiples des agrégats pendant un même scope ;
- les repositories sont utilisés pour les écritures ;
- les Query Services sont utilisés pour les lectures ;
- les lectures projettent directement les données vers des DTO ;
- aucun UnitOfWork explicite supplémentaire n'est introduit ;
- les entités sont comparées selon leur identifiant ;
- la concurrence optimiste repose sur RowVersion ;
- les mappings Entity Framework Core sont externalisés ;
- les services d'e-mails sont indépendants des abstractions d'envoi d'ASP.NET Core Identity ;
- les templates d'e-mails sont embarqués dans l'Infrastructure ;
- les durées de vie des différents tokens Identity sont séparées ;
- les dates persistées sont conservées en UTC.

Ces décisions sont détaillées dans la documentation d'architecture existante.

## 12. Tests et intégration continue

Le projet accorde une importance particulière aux tests et à la couverture du code.

Les tests couvrent les différentes couches de l'application ainsi que les comportements JavaScript.

Les tests d'infrastructure utilisent Testcontainers et nécessitent Docker par défaut. `BUDGETMANAGER_SQLSERVER_CONNECTION` permet de réutiliser une instance SQL Server existante.

Les tests C# de la couche Web ne nécessitent pas Docker.

Les tests JavaScript utilisent Vitest avec jsdom.

Le workflow `.github/workflows/ci.yml` prend en charge la restauration des dépendances, la compilation et l'exécution des tests .NET et JavaScript.

Le workflow indépendant [Mutation tests](../../.github/workflows/mutation-tests.yml) exécute Stryker.NET pour Domain, Application, Infrastructure et Web à chaque pull request vers `main`, tous les cinq commits sur `main` et sur déclenchement manuel. Chaque couche a un seuil bloquant de 95 %. Les analyses [Infrastructure et Web](../fr/testing.md#strykernet-dans-github-actions) s'exécutent sans Docker ni SQL Server.

Les rapports de tests et de couverture sont utilisés pour identifier les comportements insuffisamment testés et prévenir les régressions.

L'objectif est une couverture élevée et pertinente, et non l'obtention artificielle d'un pourcentage.

## 13. Outils de développement

Le [README](../../README.fr.md#prérequis) indique le SDK .NET 10 pour la compilation. Les tests JavaScript nécessitent Node.js et npm. Les [tests Infrastructure](../fr/testing.md#prérequis-docker) utilisent un moteur Docker opérationnel et démarrent leur propre SQL Server via Testcontainers. Pour exécuter l'application Web localement, configurer la connexion à SQL Server et les paramètres de développement décrits dans la [documentation Web](../fr/web.md#user-secrets) et la [documentation Infrastructure](../fr/infrastructure.md). La [restauration des bibliothèques Web](../fr/tools.md#restore_solutionbat) utilise LibMan.

Les scripts suivants sont présents dans le dépôt :

- `tools/configure_desktop.bat`
- `tools/restore_solution.bat`
- `tools/clean_solution.bat`
- `tools/compress_solution.bat`
- `tools/test_solution.bat`
- `tools/mutation_test_solution.bat` pour les [tests de mutation des couches Domain, Application, Infrastructure et Web](../fr/testing.md#tests-de-mutation-avec-strykernet) avec Stryker.NET, exécutés séparément. Pour Infrastructure, le script active le mode rapide de `BudgetManager.Infrastructure.Tests`. Pour Web, il exécute `BudgetManager.Web.Tests` sans Docker ni SQL Server.

Exemples de commandes :

```bat
tools\test_solution.bat --domain --no-open
tools\test_solution.bat --application --no-open
tools\test_solution.bat --infrastructure --no-open
tools\test_solution.bat --web --no-open
tools\test_solution.bat --js --no-open
tools\test_solution.bat --web --js --no-open
tools\test_solution.bat --infrastructure --verbose
```

Sans sélecteur de groupe, `test_solution.bat` exécute l'ensemble des groupes de tests, hors analyse de mutation.

La sortie est résumée par défaut; `--verbose` affiche tous les logs des tests.
En cas d'échec, les logs complets de la commande concernée sont affichés.

Consulter la documentation et les scripts eux-mêmes pour vérifier les options disponibles.

## 14. Documentation de référence

Le README constitue le point d'entrée de la documentation.

Les documents de référence couvrent notamment :

- l'architecture ;
- le domaine ;
- l'Application ;
- l'Infrastructure ;
- la couche Web ;
- les conventions de développement ;
- les décisions d'architecture ;
- les tests ;
- la couverture ;
- les outils et commandes.

La documentation publique s’ouvre en anglais dans [README.md](../../README.md). Sa version française commence dans [README.fr.md](../../README.fr.md). Les pages techniques de `docs/en` et `docs/fr` portent les mêmes noms. Chaque page, y compris le [README des tests JavaScript](../../tests/BudgetManager.Web.JsTests/README.fr.md), propose un lien vers sa traduction. Les documents internes `AGENTS.md`, `PROJECT_CONTEXT.md` et `PROJECT_STATUS.md` restent en français.

## 15. Organisation du travail

Le développement est réalisé progressivement, fonctionnalité par fonctionnalité.

Une fonctionnalité est généralement abordée selon les étapes suivantes :

1. Analyse du besoin et du code existant.
2. Validation des choix fonctionnels et techniques nécessaires.
3. Implémentation dans les couches concernées.
4. Intégration dans l'interface.
5. Localisation.
6. Adaptation des tests.
7. Vérification des résultats et de la couverture.
8. Validation des modifications.
9. Commit Git sur demande explicite.

Les instructions permanentes de collaboration sont définies dans `AGENTS.md`.

L'état d'avancement évolutif est conservé dans `PROJECT_STATUS.md`.

Ces fichiers complètent la documentation existante sans la remplacer.
