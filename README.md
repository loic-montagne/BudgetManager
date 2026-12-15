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

## Documentation

- [Architecture](docs/architecture.md)
- [Domaine](docs/domain.md)
- [Application](docs/application.md)
- [Infrastructure](docs/infrastructure.md)
- [Web](docs/web.md)
- [Tests](docs/testing.md)
- [Couverture des tests](docs/tests_coverage.md)
- [Décisions d’architecture](docs/decisions.md)
- [Conventions de développement](docs/conventions.md)
- [Outils et commandes](docs/tools.md)

## Prérequis

- SDK .NET 10 ;
- Docker pour `BudgetManager.Infrastructure.Tests` par défaut, ou une instance SQL Server indiquée par `BUDGETMANAGER_SQLSERVER_CONNECTION` ;
- Node.js LTS et npm pour `BudgetManager.Web.JsTests`.

Sous Windows, Docker Desktop avec le backend WSL 2 est recommandé. Les instructions d'installation et de vérification sont détaillées dans [Tests](docs/testing.md).

Le poste de développement peut être préparé automatiquement avec `tools\configure_desktop.bat`. Les scripts et commandes disponibles sont décrits dans [Outils et commandes](docs/tools.md).

## Construire et tester

```bash
dotnet restore BudgetManager.sln
dotnet build BudgetManager.sln --configuration Release --no-restore
dotnet test --solution BudgetManager.sln --configuration Release --no-build
```

Les tests du domaine se trouvent dans `tests/BudgetManager.Domain.Tests`.  
Les tests de l'application se trouvent dans `tests/BudgetManager.Application.Tests`.  
Les tests de l'infrastructure se trouvent dans `tests/BudgetManager.Infrastructure.Tests` et utilisent Testcontainers par défaut ; `BUDGETMANAGER_SQLSERVER_CONNECTION` permet de réutiliser une instance SQL Server existante.
Les tests C# de la couche Web se trouvent dans `tests/BudgetManager.Web.Tests` et ne nécessitent pas Docker.  
Les tests JavaScript se trouvent dans `tests/BudgetManager.Web.JsTests` et utilisent Vitest avec jsdom.

## Intégration continue

Le workflow `.github/workflows/ci.yml` restaure les dépendances .NET et npm, compile la solution et exécute les tests .NET **et JavaScript** à chaque push sur les branches `main` ou `master`, ainsi que pour chaque pull request.  
  
Les résultats .NET générés dans `TestResults` et le rapport de couverture JavaScript généré par Vitest sont publiés comme artefacts GitHub Actions.

Le workflow [Mutation tests](.github/workflows/mutation-tests.yml) exécute Stryker.NET en parallèle sur Domain, Application et Infrastructure à chaque pull request vers `main`, tous les cinq commits sur `main` ou sur déclenchement manuel. Chaque couche doit atteindre **95 %**. Pour Infrastructure, Stryker utilise des projets de tests dédiés aux tests rapides et aux tests SQL avec Docker. Consultez les [règles de déclenchement et les rapports](docs/testing.md#strykernet-dans-github-actions).


### Tests ciblés

`tools\test_solution.bat` permet d'exécuter uniquement les groupes utiles avec
`--domain`, `--application`, `--infrastructure`, `--web` et `--js`. Les
sélecteurs sont combinables. Par exemple :

```bat
tools\test_solution.bat --js
tools\test_solution.bat --web --js --no-open
```

Sans sélecteur, tous les groupes de tests sont exécutés.

Pour évaluer la capacité des tests Domain, Application et Infrastructure à détecter des modifications du code, lancez séparément
`tools\mutation_test_solution.bat --domain`, `tools\mutation_test_solution.bat --application` ou `tools\mutation_test_solution.bat --infrastructure`. Voir les [tests de mutation avec Stryker.NET](docs/testing.md#tests-de-mutation-avec-strykernet).
Stryker utilise les tests rapides d'Infrastructure sans Docker. Les tests SQL Server font partie de la suite .NET classique.
