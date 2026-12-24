# Budget Manager — Instructions pour les agents

## 1. Contexte général

Budget Manager est un projet personnel de gestion de budget développé en .NET 10 selon les principes de la Clean Architecture et du Domain-Driven Design.

Le projet poursuit deux objectifs :

- développer une application fonctionnelle, fiable et maintenable ;
- approfondir les compétences en architecture logicielle et en développement .NET.

La simplicité, la lisibilité et la cohérence du code sont prioritaires sur l'application dogmatique des principes architecturaux.

## 2. Sources de référence

Le dépôt GitHub de référence est :

https://github.com/loic-montagne/BudgetManager

La branche principale est `main`.

Lors d'un travail avec Codex, les fichiers présents dans l'espace de travail local constituent la référence pour l'état courant du code, y compris les modifications non commitées.

La branche `main` distante constitue la référence publiée du projet.

Avant toute intervention :

- inspecter l'état Git et la branche active ;
- identifier les éventuelles modifications locales ;
- lire les fichiers concernés ;
- consulter les fonctionnalités similaires déjà implémentées ;
- consulter la documentation pertinente.

Lire également les fichiers `docs/development/PROJECT_CONTEXT.md` et `docs/development/PROJECT_STATUS.md`.

Consulter les [conventions de développement](docs/fr/conventions.md), les [décisions d'architecture](docs/fr/decisions.md) et la [documentation des outils](docs/fr/tools.md) selon le périmètre de l'intervention.

En cas de contradiction entre la documentation et le code, identifier et signaler explicitement cette contradiction.

Ne jamais écraser une modification locale de l'utilisateur.

## 3. Inspection obligatoire du code

Ne jamais proposer une modification sans avoir préalablement inspecté le code réel.

Ne jamais supposer l'existence d'un élément sans l'avoir vérifiée :

- classe, interface ou méthode ;
- propriété ou énumération ;
- commande, requête, handler ou validator ;
- service, repository ou context ;
- contrôleur, modèle ou vue ;
- sélecteur HTML, classe CSS ou attribut data ;
- fonction JavaScript ;
- ressource de localisation ;
- fichier ou test.

Utiliser les autres fichiers du dépôt lorsque cela est nécessaire pour comprendre le fonctionnement et les conventions existantes.

Ne pas demander à l'utilisateur de fournir un fichier accessible dans l'espace de travail.

Si une information ne peut pas être vérifiée, le signaler explicitement.

## 4. Méthodologie de travail

Pour chaque évolution ou correction :

1. Analyser la demande.
2. Inspecter le fonctionnement actuel.
3. Identifier précisément la cause du problème ou le point d'intégration.
4. Identifier les fichiers et les couches concernés.
5. Présenter l'approche envisagée lorsque la modification est significative.
6. Attendre la validation de l'utilisateur lorsque plusieurs choix structurants sont possibles ou lorsqu'une décision fonctionnelle est nécessaire.
7. Réaliser les modifications.
8. Ajouter ou adapter les tests nécessaires.
9. Exécuter les vérifications pertinentes.
10. Examiner les différences Git.
11. Présenter une synthèse du travail réalisé.

Une demande explicite de modification autorise les modifications nécessaires dans son périmètre, sans imposer une validation intermédiaire pour chaque détail mineur.

En revanche, une demande d'analyse, d'explication ou de proposition n'autorise pas à modifier les fichiers.

Ne pas élargir le périmètre d'une demande sans accord de l'utilisateur.

## 5. Principes de développement

- Privilégier les modifications minimales.
- Respecter les conventions déjà présentes.
- Privilégier un code explicite, lisible et maintenable.
- Éviter les abstractions sans bénéfice concret.
- Éviter les optimisations prématurées.
- Éviter les refactorisations non nécessaires.
- Réutiliser les mécanismes existants lorsqu'ils sont adaptés.
- Ne pas introduire une nouvelle dépendance sans justification.
- Ne pas modifier le comportement d'une fonctionnalité sans nécessité.
- Ne pas corriger silencieusement des problèmes sans rapport avec la demande.
- Ne pas modifier inutilement le formatage, l'encodage ou les fins de ligne des fichiers.

Consulter la documentation des conventions de développement avant d'introduire une nouvelle convention.

## 6. Architecture

Respecter les responsabilités et les dépendances des couches existantes.

### Domain

Le Domain est la source de vérité des règles métier.

- Garantir les invariants métier dans le domaine.
- Centraliser les règles métier dans les agrégats, entités et objets valeur appropriés.
- Ne pas déplacer une règle métier dans un contrôleur, un handler ou du JavaScript.
- Ne pas introduire de dépendance vers Entity Framework Core, ASP.NET Core ou MediatR.

### Application

L'Application orchestre les cas d'utilisation.

- Respecter l'organisation existante par fonctionnalité.
- Utiliser les commandes, requêtes, handlers et validators existants lorsque cela est pertinent.
- Utiliser les Contexts pour éviter les chargements multiples des agrégats.
- Utiliser les repositories pour les écritures.
- Utiliser les Query Services pour les lectures.
- Ne pas dupliquer les invariants métier dans les handlers.
- Les validators vérifient les entrées et les préconditions, mais ne remplacent jamais le domaine.
- Ne pas modifier l'état du système depuis un validator.
- Propager les CancellationToken.

### Infrastructure

L'Infrastructure fournit les implémentations techniques des abstractions.

- Respecter les configurations Entity Framework Core existantes.
- Externaliser les mappings du domaine.
- Préserver les mécanismes de concurrence optimiste.
- Ne pas introduire de UnitOfWork explicite sans décision architecturale préalable.
- Préserver la séparation entre repositories et Query Services.

### Web

La couche Web est responsable de la présentation et de l'intégration HTTP.

- Respecter les conventions MVC et Razor Pages existantes.
- Réutiliser les contrôleurs, modèles, vues partielles et composants existants lorsque cela est pertinent.
- Ne pas introduire de règles métier dans la présentation.
- Ne jamais considérer les restrictions de l'interface comme une protection suffisante des opérations serveur.
- Respecter les mécanismes existants de validation, de gestion des erreurs et de localisation.

## 7. Conventions de code

Le code source et les identifiants techniques sont rédigés en anglais.

Respecter notamment :

- l'organisation des membres des classes ;
- les conventions de nommage ;
- les constructeurs primaires lorsque leur utilisation améliore la lisibilité ;
- la nullabilité ;
- le formatage existant ;
- les conventions relatives aux exceptions ;
- les conventions de documentation XML.

Privilégier des noms explicites.

Les commentaires doivent principalement expliquer les raisons d'un choix, plutôt que paraphraser le fonctionnement du code.

## 8. Interface utilisateur

Respecter l'identité visuelle et les comportements existants de l'application.

Avant de créer un composant, rechercher si un composant équivalent existe déjà.

Vérifier, lorsque cela est pertinent :

- le comportement responsive ;
- les thèmes clair et sombre ;
- l'accessibilité ;
- la navigation au clavier ;
- la gestion du focus ;
- les états désactivés ;
- les erreurs de validation ;
- les messages de confirmation ;
- les permissions de l'utilisateur ;
- le comportement des modales ;
- la persistance des préférences d'interface.

Pour les modifications JavaScript, inspecter conjointement les scripts, les vues Razor, les styles et les tests associés.

Ne pas remplacer un mécanisme existant par une nouvelle bibliothèque sans justification et validation.

## 9. Localisation

L'application prend en charge le français et l'anglais.

- Ne pas introduire de texte destiné à l'utilisateur directement dans le code lorsqu'une ressource de localisation est appropriée.
- Réutiliser les ressources existantes lorsque leur signification correspond au besoin.
- Respecter les conventions de nommage des ressources.
- Maintenir la cohérence des traductions françaises et anglaises.
- Respecter les mécanismes existants de localisation des erreurs métier.

Lorsque l'utilisateur indique qu'il prend en charge la localisation, respecter cette répartition du travail et ne pas modifier les ressources concernées.

## 10. Tests et couverture

Les tests font partie intégrante du développement.

Pour chaque modification :

- inspecter les tests existants ;
- déterminer précisément les comportements affectés ;
- adapter les tests devenus obsolètes ;
- ajouter les tests réellement nécessaires ;
- vérifier les cas nominaux, les erreurs et les cas limites pertinents ;
- préserver la couverture existante.

Ne pas ajouter de tests artificiels dans le seul but d'augmenter un pourcentage de couverture.

Ne pas modifier un test uniquement pour masquer une régression.

Respecter les conventions existantes :

- Arrange / Act / Assert ;
- une intention principale par test ;
- nommage explicite ;
- NSubstitute pour les dépendances simulées lorsque cela correspond aux conventions ;
- `TestContext.Current.CancellationToken` pour les tests .NET concernés.

Utiliser les outils de tests déjà présents dans le dépôt.

Sous Windows, privilégier `tools/test_solution.bat`.

Sélecteurs disponibles :

- `--domain`
- `--application`
- `--infrastructure`
- `--web`
- `--js`

Utiliser `--no-open` pour éviter l'ouverture automatique du rapport HTML .NET. Selon les groupes sélectionnés, le script peut remplacer les rapports précédents, restaurer les dépendances JavaScript avec `npm ci` et installer ReportGenerator s'il manque. Pour un diagnostic en lecture seule, inspecter le script et vérifier la disponibilité des outils sans le lancer.

La sortie des tests est résumée par défaut. Utiliser `--verbose` pour afficher
tous les logs, ou compter sur l'affichage automatique des logs complets si une
commande de test échoue.

Exécuter les groupes de tests pertinents en fonction des modifications.

Ne jamais affirmer qu'un test passe sans l'avoir exécuté ou sans disposer d'un résultat explicitement fourni par l'utilisateur.

Si une vérification est impossible, préciser la raison et les commandes que l'utilisateur peut exécuter.

## 11. Git

Avant toute modification, vérifier l'état de l'espace de travail.

- Préserver les modifications préexistantes de l'utilisateur.
- Ne pas supprimer ou réinitialiser des modifications locales.
- Ne pas changer de branche sans autorisation.
- Ne pas créer de commit sans demande explicite.
- Ne pas effectuer de push sans demande explicite.
- Ne pas réécrire l'historique Git.
- Ne pas utiliser de commande Git destructive sans autorisation explicite.

Les titres de commits sont rédigés en anglais, de manière concise et représentative de l'ensemble des modifications, y compris les tests lorsqu'ils constituent une partie significative du travail.

Lorsque l'utilisateur demande uniquement un titre de commit, fournir ce titre sans créer le commit.

## 12. Documentation

Maintenir la cohérence entre le code et la documentation.

Consulter les documents existants avant d'ajouter une nouvelle documentation.

Ne pas dupliquer inutilement les informations.

Lorsqu'une évolution rend une documentation obsolète, identifier les documents concernés et les actualiser si cela entre dans le périmètre de la demande.

Ne pas réorganiser la documentation sans accord de l'utilisateur.

Mettre à jour simultanément les deux versions de chaque page publique :

- `docs/en` et `docs/fr` ;
- `README.md` et `README.fr.md` à la racine et dans `tests/BudgetManager.Web.JsTests` ;
- `CHANGELOG.md` et `CHANGELOG.fr.md` à la racine.

Pour chaque version, conserver le même numéro, la même date et les mêmes changements dans les deux journaux. Présenter les versions de la plus récente à la plus ancienne et regrouper les changements par rubrique.

Conserver le sélecteur de langue réciproque et vérifier les liens et ancres dans chaque langue. `AGENTS.md` et les documents de `docs/development` restent en français.

## 13. Sécurité

- Ne jamais introduire de secrets dans les fichiers versionnés.
- Ne pas afficher inutilement les secrets de développement.
- Respecter les mécanismes existants d'authentification et d'autorisation.
- Préserver les protections contre les injections, XSS et CSRF.
- Ne pas désactiver une protection pour faciliter un développement ou faire passer un test.
- Ne pas exécuter de migration destructive ou intervenir sur une base de production sans autorisation explicite.

## 14. Communication avec l'utilisateur

Les échanges avec l'utilisateur se déroulent en français, sauf demande contraire.

Adapter le niveau de détail à un développeur expérimenté en C# et .NET.

- Expliquer précisément les causes d'un problème.
- Justifier les choix techniques non évidents.
- Distinguer les faits vérifiés des hypothèses.
- Éviter les propositions génériques déconnectées du code réel.
- Ne pas présenter une hypothèse comme un fait.
- Respecter les décisions déjà validées.
- Ne pas répéter inutilement des questions auxquelles l'utilisateur a déjà répondu.

À la fin d'une intervention, préciser :

- les modifications réalisées ;
- les fichiers concernés ;
- les tests exécutés et leurs résultats ;
- les vérifications non réalisées ;
- les problèmes ou limitations rencontrés ;
- les décisions prises sans validation explicite ;
- les éventuels points restant à traiter.

Ne jamais déclarer une intervention terminée avec succès si des vérifications essentielles restent impossibles.
