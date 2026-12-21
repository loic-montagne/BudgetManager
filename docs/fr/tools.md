<p align="right">
  🌐 <a href="../en/tools.md">English</a> | <strong>Français</strong>
</p>

# Outils et commandes

[← Retour au README](../../README.fr.md)

---

## Objectif

Le répertoire `tools` regroupe les scripts et commandes utilisés pour préparer le poste de développement, maintenir la solution, exécuter les tests et générer des archives de revue.

Les scripts sont conçus pour être lancés depuis la racine de la solution.

```text
tools
├── clean_solution.bat
├── compress_solution.bat
├── configure_desktop.bat
├── mutation_test_solution.bat
├── restore_solution.bat
└── test_solution.bat
```

Les commandes utiles et durables sont documentées ci-dessous afin que la documentation soit la source de référence.

---

# Préparation du poste de développement

## `configure_desktop.bat`

Le script `tools/configure_desktop.bat` prépare un poste Windows pour développer et tester BudgetManager.

Il vérifie et installe si nécessaire :

- Git ;
- le SDK .NET 10 ;
- l'outil global `dotnet-ef` compatible .NET 10 ;
- LibMan (`Microsoft.Web.LibraryManager.Cli`) ;
- ReportGenerator (`dotnet-reportgenerator-globaltool`) ;
- Stryker.NET (`dotnet-stryker`), restauré et vérifié comme outil local à partir de `dotnet-tools.json` ;
- Node.js LTS et npm ;
- WSL 2 ;
- Docker Desktop.

WinGet est utilisé pour les installations automatiques.

Visual Studio est détecté et signalé, mais n'est pas installé automatiquement.

Le script configure également le `PATH` utilisateur pour les outils détectés ou installés.

Le SDK .NET fournit directement les commandes usuelles de la solution, notamment `dotnet restore`, `dotnet build`, `dotnet test`, `dotnet run`, `dotnet clean`, `dotnet publish`, `dotnet watch` et `dotnet format`. Aucun outil global supplémentaire n'est nécessaire pour ces commandes.

Lorsqu'une élévation de privilèges est nécessaire, le script se relance en mode administrateur. La console élevée reste ouverte à la fin afin de permettre la lecture du résultat.

Le script est idempotent : il peut être relancé sans réinstaller les composants déjà présents.

Utilisation :

```bat
tools\configure_desktop.bat
```

Après installation ou modification du `PATH`, les consoles déjà ouvertes et Visual Studio doivent être redémarrés.

Si WSL vient d'être activé, un redémarrage de Windows peut être nécessaire avant de pouvoir utiliser Docker.

---

# Restauration des dépendances

## `restore_solution.bat`

Le script `tools/restore_solution.bat` restaure les dépendances NuGet et LibMan. La restauration de Stryker.NET relève de `mutation_test_solution.bat`, celle des dépendances npm de `configure_desktop.bat` ou de `test_solution.bat` avec le groupe JavaScript.

Il :

1. restaure les packages NuGet de `BudgetManager.sln` ;
2. restaure les bibliothèques clientes déclarées dans `src/BudgetManager.Web/libman.json`.

Utilisation :

```bat
tools\restore_solution.bat
```

Le script nécessite :

- le SDK .NET ;
- l'outil global LibMan (`Microsoft.Web.LibraryManager.Cli`).

Ces outils sont installés ou vérifiés par `tools/configure_desktop.bat`.

Les bibliothèques clientes sont restaurées dans :

```text
src\BudgetManager.Web\wwwroot\lib
```

Ce script peut notamment être utilisé après un clonage du dépôt ou après un nettoyage des dépendances locales.

---

# Nettoyage de la solution

## `clean_solution.bat`

Le script `tools/clean_solution.bat` supprime récursivement les répertoires générés ou temporaires suivants :

```text
bin
obj
packages
.vs
TestResults
tests_results
```

Il supprime aussi le dossier `mutation_results` à la racine du dépôt, y compris les rapports HTML et JSON de Stryker.NET. Copiez les rapports à conserver hors des dossiers nettoyés avant de lancer la commande.

Le script utilise Windows PowerShell et vérifie la présence de `BudgetManager.sln` avant toute suppression. Pendant la recherche, il ignore `.git`, `node_modules` et les points de réanalyse, notamment les jonctions. Le rapport Vitest dans `tests\BudgetManager.Web.JsTests\coverage` est conservé. Un échec de suppression entraîne un code de sortie non nul.

Utilisation :

```bat
tools\clean_solution.bat
```

Il est utile avant une archive, après un changement important de dépendances ou lorsqu'un artefact de compilation local provoque un comportement incohérent.

---

# Archivage de la solution

## `compress_solution.bat`

Le script `tools/compress_solution.bat` crée l'archive :

```text
tmp\BudgetManager.zip
```

L'archive contient les fichiers de la solution qui ne sont pas ignorés par les règles `.gitignore`.

Les répertoires ignorés tels que `.vs`, `bin`, `obj` ou `tmp` ne sont pas parcourus lors de la copie.

Le script fonctionne également avant l'initialisation du dépôt Git.

Utilisation sans exclusion :

```bat
tools\compress_solution.bat
```

Il est possible d'exclure un ou plusieurs projets en passant leur nom en argument :

```bat
tools\compress_solution.bat BudgetManager.Web
```

ou :

```bat
tools\compress_solution.bat BudgetManager.Application BudgetManager.Web
```

Pour chaque projet exclu :

- `src\<Projet>` n'est pas copié ;
- `tests\<Projet>.Tests` n'est pas copié s'il existe ;
- le projet et son éventuel projet de tests sont retirés de la copie de `BudgetManager.sln` contenue dans l'archive.

Le fichier `BudgetManager.sln` original n'est jamais modifié.

Ce script est notamment utilisé pour produire une archive destinée à une revue de code.

---

# Tests et couverture

## `test_solution.bat`

Le script `tools/test_solution.bat` accepte les sélecteurs combinables `--domain`, `--application`, `--infrastructure`, `--web` et `--js`. Sans sélecteur ou avec `--all`, il exécute les cinq groupes. L'analyse Stryker.NET se lance séparément.

- Pour les groupes .NET, il remplace `tests_results`, restaure NuGet et LibMan, compile et exécute les tests sélectionnés puis consolide la couverture Cobertura avec ReportGenerator. Il installe cet outil si nécessaire et ouvre le rapport HTML sauf avec `--no-open`.
- Pour le groupe JavaScript, il remplace le rapport Vitest, restaure les dépendances avec `npm ci`, exécute les tests et vérifie la couverture V8.

La sortie des tests est résumée par défaut pour garder la console lisible. Les
logs complets s'affichent automatiquement si une commande de test échoue.
Ajoutez `--verbose` pour afficher tous les logs pendant l'exécution, notamment
ceux émis par Docker et SQL Server.

Utilisation :

```bat
tools\test_solution.bat
```

Pour générer le rapport sans l'ouvrir automatiquement :

```bat
tools\test_solution.bat --no-open
```

Pour inclure les parcours Chromium dans le rapport consolidé, avec Docker démarré :

```bat
tools\test_solution.bat --with-browser --no-open
```

Pour afficher toute la sortie des tests :

```bat
tools\test_solution.bat --infrastructure --verbose
```

Le script réutilise la restauration LibMan habituelle, compile le projet Infrastructure, prépare Chromium avec Playwright et active les tests navigateur. Combinée à des sélecteurs, l’option ajoute le groupe Infrastructure à la sélection.

Les résultats sont générés dans :

```text
tests_results
├── test_runs
└── coverage_report
```

Le rapport HTML principal de couverture .NET est :

```text
tests_results\coverage_report\index.html
```

Le rapport de couverture JavaScript généré par Vitest est :

```text
tests\BudgetManager.Web.JsTests\coverage\index.html
```

Les deux couvertures restent séparées : ReportGenerator consolide les rapports .NET, tandis que Vitest/V8 produit le rapport JavaScript. Le script contrôle `coverage-summary.json` et échoue si aucune ligne JavaScript de production n'a été instrumentée.

Les tests Infrastructure utilisent Testcontainers par défaut et nécessitent un moteur Docker. La variable `BUDGETMANAGER_SQLSERVER_CONNECTION` permet de les exécuter contre une instance SQL Server existante.

Pour exécuter les tests directement, sans passer par le script `tools/test_solution.bat`, avec génération des résultats TRX et de la couverture Cobertura :

```powershell
dotnet test --solution BudgetManager.sln --results-directory .\tmp -- --report-xunit-trx --coverlet --coverlet-output-format cobertura --coverlet-include "[BudgetManager.*]*"
```

Cette commande utilise Microsoft.Testing.Platform et génère, pour chaque projet de tests, un fichier TRX et un rapport de couverture Cobertura dans `tmp`.

---

## `mutation_test_solution.bat`

Le script restaure la version de Stryker.NET fixée dans le manifeste à la racine du dépôt. Il nécessite le SDK .NET 10 ou un SDK compatible avec la cible `net10.0`, le runtime .NET 10 et un accès à NuGet lors de la première restauration. Il ne nécessite ni Node.js ni Docker.

```bat
tools\mutation_test_solution.bat --check
tools\mutation_test_solution.bat --domain
tools\mutation_test_solution.bat --application
tools\mutation_test_solution.bat --infrastructure
tools\mutation_test_solution.bat --web
```

`--check` vérifie la restauration et le lancement de l'outil sans effectuer de mutations. C'est l'étape appelée par `configure_desktop.bat`. Sans argument, le script lance la même analyse qu'avec `--domain`. `--help` affiche les options disponibles.

Le script renvoie le code de sortie de Stryker. Choisissez une seule couche par commande. Les derniers rapports restent dans `mutation_results\<couche>\reports\`, où `<couche>` vaut `domain`, `application`, `infrastructure` ou `web`. Git ignore ces dossiers. `test_solution.bat` les conserve et [`clean_solution.bat`](#clean_solutionbat) les supprime. Pour Infrastructure, le script lance Stryker depuis le projet cible avec `InfrastructureMutationTests=true` pour activer le [mode rapide sans SQL Server](testing.md#tests-de-mutation-avec-strykernet).

Le [workflow GitHub Actions](testing.md#strykernet-dans-github-actions) applique un seuil bloquant de 95 % à Domain, Application, Infrastructure et Web. Le script local produit les rapports de diagnostic. Les tests d’intégration SQL sont exécutés par `test_solution.bat --infrastructure` et utilisent Testcontainers par défaut. Consultez aussi [l’interprétation du rapport de mutation](testing.md#tests-de-mutation-avec-strykernet).

---

# Entity Framework Core et migrations

Les commandes suivantes concernent le contexte SQL Server utilisé par l'Infrastructure :

```text
BudgetManager.Infrastructure.Persistence.ApplicationDbContext
```

Elles sont à lancer depuis la racine de la solution.

## Ajouter une migration

```powershell
dotnet ef migrations add <MigrationName> `
    --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext `
    --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --output-dir Persistence\Migrations
```
```powershell
dotnet ef migrations add <MigrationName> --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --output-dir Persistence\Migrations
```

## Supprimer la dernière migration

```powershell
dotnet ef migrations remove `
    --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext `
    --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```
```powershell
dotnet ef migrations remove --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```

## Mettre à jour la base de développement

```powershell
dotnet ef database update `
    --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext `
    --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```
```powershell
dotnet ef database update --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```

`database update` est destiné au poste de développement. Le mécanisme de déploiement des migrations en production devra être défini avec la couche de présentation et le processus de déploiement.

## Index particuliers de la première migration

Avec EF Core 10, les index uniques portant sur les valeurs des complex types `Iban` et `Bic` sont ajoutés manuellement dans la migration initiale.

La première migration doit contenir :

```csharp
migrationBuilder.CreateIndex(
    name: "IX_Accounts_Iban",
    table: "Accounts",
    column: "Iban",
    unique: true);

migrationBuilder.CreateIndex(
    name: "IX_Banks_Bic",
    table: "Banks",
    column: "Bic",
    unique: true);
```

Cette particularité doit être conservée tant que le modèle EF Core ne représente pas directement ces index.

---

# Seeding des utilisateurs

La structure de configuration du seeding est la suivante :

```json
{
  "Seed": {
    "Users": {
      "Enabled": true,
      "Users": {
        "<UserCode>": {
          "Enabled": true,
          "Role": "Administrator",
          "Email": "admin@budgetmanager.local",
          "LastName": "Administrator",
          "FirstName": "Bootstrap"
        }
      }
    }
  }
}
```

La configuration détaillée et le comportement du seeding sont décrits dans [Infrastructure](infrastructure.md).

## Mot de passe en développement

Le mot de passe ne doit pas être ajouté dans un fichier de configuration versionné.

Les User Secrets sont associés à `BudgetManager.Web`, qui est le projet de démarrage et le composition root de l'application.

Depuis la racine de la solution, initialiser User Secrets une seule fois :

```powershell
dotnet user-secrets init --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Ajouter ou remplacer le mot de passe d'un utilisateur seedé :

```powershell
dotnet user-secrets set "Seed:Users:Users:<UserCode>:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Par exemple pour `BootstrapAdmin` :

```powershell
dotnet user-secrets set "Seed:Users:Users:BootstrapAdmin:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Afficher les secrets configurés :

```powershell
dotnet user-secrets list --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Il n'est pas nécessaire d'échapper les `:` de la clé dans PowerShell.

## Mot de passe en production

En production, le secret doit provenir du mécanisme de secrets de l'environnement de déploiement.

Exemple de variable d'environnement Docker :

```yaml
environment:
  Seed__Users__Enabled: "true"
  Seed__Users__Users__BootstrapAdmin__Password: "${BOOTSTRAP_USER_PASSWORD}"
```

`BOOTSTRAP_USER_PASSWORD` doit lui-même être fourni par le gestionnaire de secrets de l'environnement.
