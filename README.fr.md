<p align="right">
  🌐 <a href="README.md">English</a> | <strong>Français</strong>
</p>

# BudgetManager

Projet personnel de gestion de budget.

Le but de ce projet est de me permettre de monter en compétences sur la Clean Architecture et les principes du Domain-Driven Design.

Certains choix techniques ne suivent pas strictement l’ensemble des recommandations associées à ces approches. J’ai privilégié un équilibre entre simplicité, lisibilité du code et respect des principes architecturaux, dans le contexte d’une application de taille limitée.

## État du projet

La solution contient actuellement les couches suivantes :

- Domain ;
- Application ;
- Infrastructure ;
- Web MVC / Razor Pages ;
- tests unitaires et d'intégration associés.

La couche Web utilise ASP.NET Core Identity pour l'authentification, la gestion du profil, la confirmation d'adresse e-mail, la récupération de mot de passe et la double authentification.

La [page du budget](docs/fr/web.md#page-du-budget) affiche les dépenses, les entrées et les soldes. Les utilisateurs autorisés peuvent gérer et réordonner les catégories et les transactions, saisir des virements vers ou depuis un compte externe et consulter le récapitulatif des opérations bancaires calculées.

La [page d’accueil](docs/fr/web.md#accueil) présente chaque budget suivi avec ses indicateurs prévisionnels et cinq widgets personnalisables, dont l’analyse de l’épargne.

## Documentation

- [Architecture](docs/fr/architecture.md)
- [Domaine](docs/fr/domain.md)
- [Application](docs/fr/application.md)
- [Infrastructure](docs/fr/infrastructure.md)
- [Web](docs/fr/web.md)
- [Tests](docs/fr/testing.md)
- [Couverture des tests](docs/fr/tests_coverage.md)
- [Décisions d’architecture](docs/fr/decisions.md)
- [Conventions de développement](docs/fr/conventions.md)
- [Outils et commandes](docs/fr/tools.md)

## Prérequis

- SDK .NET 10 ;
- Docker pour `BudgetManager.Infrastructure.Tests` par défaut, ou une instance SQL Server indiquée par `BUDGETMANAGER_SQLSERVER_CONNECTION` ;
- Node.js LTS et npm pour `BudgetManager.Web.JsTests`.

Sous Windows, Docker Desktop avec le backend WSL 2 est recommandé. Les instructions d'installation et de vérification sont détaillées dans [Tests](docs/fr/testing.md).

Le poste de développement peut être préparé automatiquement avec `tools\configure_desktop.bat`. Les scripts et commandes disponibles sont décrits dans [Outils et commandes](docs/fr/tools.md).

## Construire et tester

```bash
dotnet restore BudgetManager.sln
dotnet build BudgetManager.sln --configuration Release --no-restore
dotnet test --solution BudgetManager.sln --configuration Release --no-build
```

- Les tests du domaine se trouvent dans `tests/BudgetManager.Domain.Tests`.
- Les tests de l'application se trouvent dans `tests/BudgetManager.Application.Tests`.
- Les tests de l'infrastructure se trouvent dans `tests/BudgetManager.Infrastructure.Tests` et utilisent Testcontainers par défaut ; `BUDGETMANAGER_SQLSERVER_CONNECTION` permet de réutiliser une instance SQL Server existante.
- Les tests C# de la couche Web se trouvent dans `tests/BudgetManager.Web.Tests` et ne nécessitent pas Docker.
- Les [tests JavaScript](tests/BudgetManager.Web.JsTests/README.fr.md) se trouvent dans `tests/BudgetManager.Web.JsTests` et utilisent Vitest avec jsdom.

## Intégration continue

Le workflow `.github/workflows/ci.yml` restaure les dépendances .NET et npm, compile la solution et exécute les tests .NET **et JavaScript** à chaque push sur les branches `main` ou `master`, ainsi que pour chaque pull request.

Les résultats .NET générés dans `TestResults` et le rapport de couverture JavaScript généré par Vitest sont publiés comme artefacts GitHub Actions.

Le workflow [Mutation tests](.github/workflows/mutation-tests.yml) exécute Stryker.NET en parallèle sur Domain, Application, Infrastructure et Web à chaque pull request vers `main`, tous les cinq commits sur `main` ou sur déclenchement manuel. Chaque couche doit atteindre un score de mutation d’au moins **95 %**. Les tests de mutation Infrastructure et Web s'exécutent sans Docker ni SQL Server. Consultez les [règles de déclenchement et les rapports](docs/fr/testing.md#strykernet-dans-github-actions).


### Tests ciblés

`tools\test_solution.bat` permet d'exécuter uniquement les groupes utiles avec
`--domain`, `--application`, `--infrastructure`, `--web` et `--js`. Les
sélecteurs sont combinables. Par exemple :

```bat
tools\test_solution.bat --js
tools\test_solution.bat --web --js --no-open
```

Sans sélecteur, tous les groupes de tests sont exécutés.

La sortie des tests est résumée par défaut. Ajoutez `--verbose` pour afficher
tous les logs, notamment ceux de Docker et SQL Server. Les logs complets
s'affichent automatiquement en cas d'échec d'une commande de test.

Pour évaluer la capacité des tests à détecter des modifications du code, lancez `tools\mutation_test_solution.bat` avec `--domain`, `--application`, `--infrastructure` ou `--web`. Les tests de mutation Infrastructure et Web s'exécutent sans Docker ni SQL Server. Voir les [tests de mutation avec Stryker.NET](docs/fr/testing.md#tests-de-mutation-avec-strykernet).
