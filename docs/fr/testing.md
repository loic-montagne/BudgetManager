<p align="right">
  🌐 <a href="../en/testing.md">English</a> | <strong>Français</strong>
</p>

# Tests

[← Retour au README](../../README.fr.md)

---

## Objectif

Les tests ont pour objectif de détecter rapidement les régressions fonctionnelles tout en conservant une suite de tests lisible, maintenable et suffisamment indépendante des détails d'implémentation.

L'objectif n'est pas d'obtenir artificiellement 100 % de couverture de code, mais de couvrir l'ensemble des comportements métier significatifs.

---

# Organisation

Les tests sont répartis selon les différentes couches de l'application.

```
tests
├── BudgetManager.Domain.Tests
├── BudgetManager.Application.Tests
├── BudgetManager.Infrastructure.Tests
├── BudgetManager.Web.Tests
└── BudgetManager.Web.JsTests
```

Chaque projet de tests est responsable d'une seule couche.

`BudgetManager.Web.Tests` couvre la couche de présentation ASP.NET Core avec des tests unitaires ciblés sur les comportements Web.

## Plateforme de tests

La solution utilise Microsoft.Testing.Platform comme runner de tests .NET.

Les projets de tests utilisent xUnit v3. La couverture de code est collectée avec `coverlet.MTP` et peut être générée au format Cobertura. Les résultats de tests au format TRX sont produits par l'intégration xUnit pour Microsoft.Testing.Platform.

La sélection de Microsoft.Testing.Platform comme runner est définie dans le fichier `global.json` à la racine de la solution.

## Tests de mutation avec Stryker.NET

[Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) introduit temporairement des modifications dans le code compilé de la couche sélectionnée et vérifie si les tests les détectent. Par exemple, remplacer `>` par `>=` dans une limite de longueur doit faire échouer le test qui accepte la longueur maximale.

Depuis la racine du dépôt, lancez cette analyse séparément de la couverture Coverlet.

```bat
tools\mutation_test_solution.bat --domain
tools\mutation_test_solution.bat --application
tools\mutation_test_solution.bat --infrastructure
tools\mutation_test_solution.bat --web
```

Chaque commande utilise uniquement les tests de la couche choisie.

| Option | Projet ciblé | Configuration des tests |
| --- | --- | --- |
| `--domain` | `BudgetManager.Domain.csproj` | [BudgetManager.Domain.Tests](../../tests/BudgetManager.Domain.Tests/stryker-config.json) |
| `--application` | `BudgetManager.Application.csproj` | [BudgetManager.Application.Tests](../../tests/BudgetManager.Application.Tests/stryker-config.json) |
| `--infrastructure` | `BudgetManager.Infrastructure.csproj` | [Configuration Stryker](../../src/BudgetManager.Infrastructure/stryker-config.json) et [mode rapide de BudgetManager.Infrastructure.Tests](../../tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj) |
| `--web` | `BudgetManager.Web.csproj` | [BudgetManager.Web.Tests](../../tests/BudgetManager.Web.Tests/stryker-config.json) |

Les configurations utilisent le lanceur `mtp` pour xUnit v3. Ce lanceur est [en préversion](https://stryker-mutator.io/docs/stryker-net/configuration/#test-runner-string) dans la version installée. Pour Infrastructure, le script local et le workflow GitHub Actions définissent `InfrastructureMutationTests=true` dans l’environnement de Stryker. MSBuild compile alors `BudgetManager.Infrastructure.Tests` en mode rapide, sans les scénarios SQL Server et Web ni leurs dépendances. Les sorties de compilation et les fichiers de restauration de ce mode sont isolés dans `bin/mutation` et `obj/mutation`.

Pour exécuter directement cette sélection sans lancer Stryker :

```powershell
dotnet test --project tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj -p:InfrastructureMutationTests=true
```

Stryker analyse tout le code Infrastructure avec les seuls tests rapides. Les mutations atteintes uniquement par les tests SQL peuvent donc apparaître comme `NoCoverage`. Le score décrit la capacité des tests rapides à détecter les mutations de l'ensemble de la couche.

Les tests rapides vérifient en mémoire les opérations des migrations EF Core, notamment les contraintes du schéma, les index ajoutés manuellement et le transfert des associations de catégories. Les tests d'intégration SQL vérifient leur exécution sur une vraie base.

Le profil rapide compare aussi le modèle relationnel au dernier instantané EF Core. Ce contrôle s'exécute en mémoire et détecte les écarts de schéma qui nécessiteraient une migration.

Les tests de pagination interceptent les commandes SQL générées par EF Core et fournissent des résultats simulés sans ouvrir de connexion. Les tests du dépôt générique vérifient l'état des entités suivies par EF Core en interceptant la sauvegarde avant l'écriture.

L'analyse Web exécute `BudgetManager.Web.Tests` sans Docker ni SQL Server. GitHub Actions impose un score de mutation de 95 % sur le projet C# Web. La suite JavaScript est exécutée séparément avec Vitest.

Ouvrez le rapport `mutation-report.html` correspondant pour examiner les mutations par fichier et par ligne.

- `mutation_results/domain/reports/mutation-report.html`
- `mutation_results/application/reports/mutation-report.html`
- `mutation_results/infrastructure/reports/mutation-report.html`
- `mutation_results/web/reports/mutation-report.html`

Le rapport `mutation-report.json` contient les résultats exploitables par un script.

Les rapports sont conservés lorsque vous lancez `test_solution.bat`. Pour comparer deux analyses, sauvegardez-les avant de relancer Stryker.NET ou d’exécuter [`clean_solution.bat`](tools.md#clean_solutionbat).

- **Killed** indique qu'au moins un test a détecté la modification.
- **Survived** indique que les tests ont réussi malgré la modification. Vérifiez si elle change un comportement attendu avant d'ajouter un test.
- **NoCoverage** signale une mutation que les tests de la couche sélectionnée n'atteignent pas.
- **Timeout** signale un dépassement de délai, comptabilisé comme une détection. Examinez ces cas séparément.

Le [score de mutation](https://stryker-mutator.io/docs/mutation-testing-elements/mutant-states-and-metrics/) inclut les mutations non couvertes dans son dénominateur. Les mutations ignorées ou impossibles à compiler en sont exclues. Le script local applique lui aussi un seuil bloquant de 95 % à chaque couche.

Voir aussi les [options du script](tools.md#mutation_test_solutionbat).

### Stryker.NET dans GitHub Actions

Le workflow [Mutation tests](../../.github/workflows/mutation-tests.yml) analyse systématiquement Domain, Application, Infrastructure et Web pour les pull requests qui ciblent `main`. Pour le lancer manuellement une fois le workflow présent sur la branche par défaut, ouvrez **Actions → Mutation tests → Run workflow**, choisissez la branche et confirmez.

À chaque push sur `main`, le job `cadence` consulte l'historique des exécutions GitHub Actions en lecture seule. Le [script de comptage](../../.github/scripts/mutation-cadence.sh) lance une première analyse de référence, puis attend au moins cinq nouveaux commits depuis la dernière analyse automatique de cette branche. Les analyses manuelles, les pull requests et les jobs ignorés ne remettent pas le compteur à zéro. Une analyse terminée en échec compte comme une exécution.

Le calcul inclut les commits introduits par une fusion. Si un push fait passer le compteur de quatre à sept, Stryker analyse une seule fois le dernier commit du push. Le décompte suivant repart de ce commit. Si aucune référence récente n'est disponible, le workflow relance les analyses. La CI classique continue de s'exécuter à chaque push sur `main`.

Les quatre couches sont analysées en parallèle sur des runners Ubuntu. Chaque job restaure la version de Stryker.NET du manifeste et échoue si les tests initiaux échouent ou si le score de mutation est inférieur à **95 %**. Infrastructure utilise les tests rapides sans service SQL, avec deux workers et une limite de 20 minutes. Web exécute la suite .NET Web avec son serveur de test en mémoire.

Dans le résumé de l'exécution, ouvrez **Artifacts** et téléchargez `mutation-Domain`, `mutation-Application`, `mutation-Infrastructure` ou `mutation-Web`. Les rapports HTML et JSON sont conservés 14 jours, y compris si le score est insuffisant. Si l'analyse s'interrompt avant de produire un rapport, l'étape de publication signale son absence.

Pour bloquer la fusion en cas d'échec, configurez les vérifications `Stryker.NET (Domain)`, `Stryker.NET (Application)`, `Stryker.NET (Infrastructure)` et `Stryker.NET (Web)` comme obligatoires dans les règles de protection de `main`.

---

# Philosophie

Les tests doivent :

- vérifier un comportement ;
- rester simples à comprendre ;
- être indépendants les uns des autres ;
- documenter le comportement attendu.

Chaque test représente une seule intention.

La duplication est préférée à une factorisation excessive lorsqu'elle améliore la lisibilité.

---

# Organisation des tests

Les tests suivent systématiquement le modèle :

- Arrange
- Act
- Assert

Exemple :

```csharp
// Arrange

...

// Act

...

// Assert

...
```

Les méthodes de test suivent la convention :

```
Méthode_Condition_RésultatAttendu
```

Exemple :

```
TransferOwnership_WhenCurrentUserIsNotOwner_Throws
```

---

# Tests du domaine

Les tests du domaine vérifient notamment :

- les invariants métier ;
- les règles de gestion ;
- les méthodes métier ;
- les objets valeur ;
- les exceptions métier.

Ils ne dépendent d'aucune infrastructure.

---

# Tests de l'application

Les tests de l'application couvrent notamment :

- les handlers ;
- les validators ;
- les behaviors ;
- les contexts ;
- les conventions d'architecture ;
- le cycle de vie des utilisateurs, notamment la génération du mot de passe temporaire, l'activation et l'envoi de l'e-mail d'activation.

Pour la création d'un utilisateur, le mot de passe n'est plus fourni ni validé par `CreateUserCommand` : il est généré par `IPasswordGenerator`. Les tests de création vérifient donc que le handler demande un mot de passe temporaire de 20 caractères, le transmet à `IUserManager`, déclenche `SendUserActivationEmailCommand` et retourne l'identifiant du compte avec la date d'expiration du lien. La politique de mot de passe choisie par l'utilisateur est testée lors de l'activation du compte, là où cette règle métier est réellement appliquée.

Ils vérifient principalement :

- les interactions entre composants ;
- les appels aux repositories et Query Services ;
- la propagation du `CancellationToken` ;
- les comportements attendus des cas d'utilisation.

---

# Tests de l'infrastructure

Les tests de l'infrastructure combinent :

- des tests unitaires pour les composants purement techniques ;
- des tests d'intégration contre une instance réelle de SQL Server lancée avec Testcontainers.

Les tests d'intégration vérifient notamment :

- l'application des migrations ;
- les opérations Identity transactionnelles, notamment l'activation d'un compte et le remplacement du mot de passe temporaire ;
- le rollback complet de l'activation si le token ou le nouveau mot de passe est invalide ;
- la conservation des informations d'activation tant que le compte n'est pas activé ;
- la configuration des providers de tokens et de leurs durées de validité ;
- la génération du mot de passe temporaire conformément à la politique Identity ;
- la conversion des dates vers le fuseau horaire configuré, y compris les différences heure d'hiver / heure d'été ;
- le mapping EF Core ;
- les contraintes et index SQL Server ;
- la concurrence optimiste via `RowVersion` ;
- les repositories ;
- les Query Services et leur traduction SQL ;
- la pagination, les tris et les recherches ;
- les complex types `Iban` et `Bic` ;
- l'audit ;
- l'initialisation et le seeding Identity.

Chaque test d'intégration utilise une base de données isolée.

## Prérequis Docker

Par défaut, `BudgetManager.Infrastructure.Tests` démarre SQL Server avec Testcontainers et nécessite un moteur Docker. La variable `BUDGETMANAGER_SQLSERVER_CONNECTION` permet de viser une instance SQL Server existante.

Sous Windows, l'environnement recommandé est Docker Desktop avec le backend WSL 2.

### Installation sous Windows

Vérifier que WSL est disponible :

```powershell
wsl --version
```

Si WSL n'est pas installé, ouvrir PowerShell en tant qu'administrateur et exécuter :

```powershell
wsl --install
```

Redémarrer Windows si l'installation le demande.

Si WSL est déjà installé, il peut être mis à jour et configuré pour utiliser WSL 2 par défaut :

```powershell
wsl --update
wsl --set-default-version 2
```

Installer ensuite Docker Desktop for Windows en conservant le backend WSL 2, puis démarrer Docker Desktop.

### Vérification

Vérifier que le client et le serveur Docker sont accessibles :

```powershell
docker version
```

Puis vérifier qu'un conteneur peut réellement être exécuté :

```powershell
docker run --rm hello-world
```

Les tests Infrastructure peuvent alors être lancés depuis la racine de la solution :

```powershell
dotnet test tests/BudgetManager.Infrastructure.Tests
```

Ils peuvent également être exécutés depuis Test Explorer dans Visual Studio. Docker Desktop doit simplement être démarré en arrière-plan.

Il n'est pas nécessaire d'installer SQL Server localement : Testcontainers démarre automatiquement le conteneur SQL Server utilisé par les tests.

Le premier lancement peut être plus long, car Docker doit télécharger l'image SQL Server si elle n'est pas encore disponible localement.

Les projets `BudgetManager.Domain.Tests` et `BudgetManager.Application.Tests` ne nécessitent pas Docker.

---

# Doubles de test

Les dépendances sont simulées avec NSubstitute lorsqu'un test unitaire ne nécessite pas l'implémentation réelle.

Les tests Domain et Application ne dépendent pas d'une base de données.

Les tests d'intégration Infrastructure utilisent SQL Server lorsque le comportement dépend de l'exécution par le moteur relationnel. Les tests rapides peuvent vérifier la traduction EF Core en inspectant le SQL généré avant son exécution.

---

# CancellationToken

Tous les tests utilisent :

```csharp
TestContext.Current.CancellationToken
```

afin de reproduire le comportement réel des cas d'utilisation.

---

# Lisibilité

Les tests privilégient la lisibilité.

Les variables possèdent des noms explicites.

Les appels de méthodes sont volontairement écrits sur plusieurs lignes lorsque cela améliore la compréhension.

---

# Régressions

Lorsqu'un bug est corrigé, un test reproduisant ce scénario doit être ajouté avant la correction lorsque cela est possible.

Les tests doivent être placés au niveau qui porte réellement la règle :

- Application pour l'orchestration, la validation et les interactions entre abstractions ;
- Infrastructure pour les comportements Identity, EF Core, SQL Server, configuration et transactions réelles ;
- Domain pour les invariants métier indépendants de toute infrastructure.

Un test devenu lié à un comportement supprimé doit être supprimé ou adapté plutôt que conservé artificiellement pour maintenir un nombre de tests ou un taux de couverture.

Les validators qui combinent validation d’identifiant et chargement d’un utilisateur doivent aussi être testés avec un identifiant vide ou inexistant afin de garantir qu’une erreur de validation est retournée sans exception secondaire.

La suite de tests constitue une protection contre les régressions fonctionnelles futures.
---

# Tests Web

Le projet `BudgetManager.Web.Tests` couvre les comportements C# propres à la couche de présentation sans dupliquer les règles métier déjà vérifiées dans Domain, Application et Infrastructure.

La suite couvre notamment :

- le protocole DataTables moderne accepté par `DataTablesModelBinder` ;
- les extensions Web et la gestion du cookie de culture ;
- l'adaptation de l'utilisateur courant à partir des claims HTTP ;
- les modèles Web et contrats de binding significatifs ;
- la localisation des erreurs métier ;
- le `RequiredLabelTagHelper` ;
- les contrôleurs MVC, leurs résultats, la propagation des paramètres vers MediatR et le contrat JSON DataTables ;
- les conventions et comportements simples des Razor PageModels Identity ;
- le démarrage ASP.NET Core et le pipeline HTTP avec le vrai `Program.cs` sur un serveur en mémoire.

Les tests de démarrage remplacent le migrateur EF Core et les services de peuplement et bloquent les connexions à la base. Ils s’exécutent dans la suite Web sans Docker. Les tests Web vérifient aussi le rendu de certaines vues Razor. `BudgetManager.Web.JsTests` couvre le JavaScript applicatif et les parcours Playwright vérifient l’interface dans Chromium.

## Tests JavaScript

Les [tests unitaires du JavaScript applicatif](../../tests/BudgetManager.Web.JsTests/README.fr.md) se trouvent dans
`tests/BudgetManager.Web.JsTests`.

Ils utilisent Vitest avec jsdom. Les scripts de production sont chargés comme modules par Vite depuis `src/BudgetManager.Web/wwwroot/js`, sans copie du code applicatif. Ce chargement permet à Vitest/V8 d'instrumenter réellement les fichiers de production et de mesurer leur couverture.

Installation des dépendances :

```bat
cd tests\BudgetManager.Web.JsTests
npm ci
```

Exécution :

```bat
npm test
```

Exécution avec couverture JavaScript :

```bat
npm run test:coverage
```

La suite couvre `phone-number.js`, `password-requirements.js`, `password-visibility.js`, `user-profile-menu.js`, `manage-profile.js` et les scripts liés à jQuery ou DataTables, notamment `sidebar.js`, `entity-manager.js` et les managers d'entités.

### Exécution globale

`tools\test_solution.bat` restaure également les dépendances npm avec `npm ci`,
exécute `npm run test:coverage` et produit le rapport HTML JavaScript dans :

```text
tests\BudgetManager.Web.JsTests\coverage\index.html
```

Le rapport HTML consolidé généré par ReportGenerator reste celui de la couverture .NET ; la couverture JavaScript est produite séparément par Vitest/V8. `test_solution.bat` vérifie également que le résumé Vitest contient bien des lignes instrumentées afin d'éviter qu'une exécution à 0 % due à un problème d'instrumentation soit considérée comme valide.

La console affiche un résumé par défaut. Utilisez `--verbose` pour afficher les
logs complets des tests, dont ceux de Docker et SQL Server. En cas d'échec,
`test_solution.bat` affiche automatiquement les logs de la commande concernée.

## Parcours navigateur

Les parcours Playwright utilisent le démarrage ASP.NET Core réel, les ressources LibMan et la base SQL Server isolée des tests Infrastructure. Chromium vérifie le filtrage des comptes par banque, le tri par IBAN, la pagination, l’association de catégories et la correction d’un nom de budget déjà utilisé. Le workflow CI restaure LibMan et installe Chromium avant d’activer ces parcours.

Les parcours du budget couvrent aussi le retrait d'une catégorie, la création et la modification de transactions avec un compte externe, la consultation en lecture seule, la suppression avec confirmation et le réordonnancement des catégories et des transactions à la souris, au tactile simulé et au clavier. Les tests de lecture et les tests HTTP vérifient le regroupement des opérations bancaires et l'absence du bloc sur un budget vide.

Sous Windows, depuis la racine du dépôt avec Docker démarré :

```bat
tools\test_solution.bat --with-browser --no-open
```

Pour exécuter uniquement les tests du dossier Web d’Infrastructure sans générer le rapport consolidé :

```powershell
Push-Location src/BudgetManager.Web
libman restore
Pop-Location
dotnet build tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj
powershell -NoProfile -File tests/BudgetManager.Infrastructure.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
$env:BUDGETMANAGER_BROWSER_TESTS = '1'
dotnet test --project tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj --no-build -- --filter-namespace 'BudgetManager.Infrastructure.Tests.Web'
```

## Contrats HTTP du budget

Les tests Infrastructure vérifient la création et la gestion des budgets, l’antiforgery et l’encodage HTML avec l’application ASP.NET Core et une base SQL Server de test. Le banc fournit l’identité de la requête pour ces scénarios. Les parcours Identity couvrent la connexion par mot de passe, le refus d’un lien de réinitialisation expiré, l’activation d’un compte, la connexion avec un code de récupération à usage unique et la mise à jour de la photo de profil.

Les contrôles HTTP vérifient aussi la confidentialité d’un budget sur sa page et ses vues partielles, ainsi que l’accès réservé aux administrateurs à la liste des comptes et à leur clôture. Les tests antiforgery couvrent la création d’une banque, la clôture d’un compte, la suppression d’une catégorie et le renvoi d’un e-mail d’activation. Un parcours Chromium vérifie la création d’une banque et la clôture d’un compte depuis les modales.
