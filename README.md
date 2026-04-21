# Devoir 4 — Application Cloud-Native avec .NET Aspire

**Cours :** 8CLD202 — Infonuagique  
**Noms et Prénoms :** AKOHA AKOUNMADOU Lovely 
**Code Permanent :** AKOD16520107



## Description

Application distribuée simulant une plateforme de publications avec images, commentaires et votes. Elle comprend un frontend MVC, une API REST, une persistance CosmosDB, du stockage Blob, de la messagerie Service Bus, des Event Hubs et trois workers de traitement asynchrone, orchestrés localement par .NET Aspire.



## Prérequis

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) — requis pour le projet AppHost
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) — requis pour les autres projets (API, Web, Workers)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) — obligatoire pour les émulateurs Azure locaux
- Docker doit être démarré en mode Linux containers
  


## Structure de la solution


Devoir4/
├── Devoir4.AppHost/          # Orchestrateur .NET Aspire (net10.0)
├── Devoir4.ServiceDefaults/  # Configuration partagée (OpenTelemetry, health checks)
├── Devoir4.ApiService/       # API REST ASP.NET Core (net9.0)
├── Devoir4.Web/              # Frontend MVC ASP.NET Core (net9.0)
├── Worker.Image/             # Worker redimensionnement d'images (net9.0)
├── Worker.Content/           # Worker modération de contenu (net9.0)
├── Worker.CosmosSync/        # Worker synchronisation CosmosDB via Event Hubs (net9.0)
└── Devoir4.Tests/            # Tests d'intégration Aspire (net10.0)




## Lancement de l'application

### 1. Démarrer Docker Desktop

Assurez-vous que Docker Desktop est démarré et que le moteur Linux est actif.

### 2. Lancement de l'AppHost


cd Devoir4.AppHost

dotnet run


### 3. Accéder aux interfaces

Une fois tous les services démarrés (2-5 minutes), ouvrez :

- **Dashboard Aspire** : `https://localhost:17084`
- **Frontend MVC** : `https://localhost:7132`
- **API Swagger** : `https://localhost:[PORT]/swagger` (voir colonne URL dans le dashboard)

L'émulateur CosmosDB peut prendre 2 à 5 minutes pour être pleinement opérationnel au premier démarrage.

### 4. Redémarrer eventhubs si nécessaire

L'émulateur Event Hubs peut parfois s'arrêter avant que son storage soit prêt. Si son état est "Exited" dans le dashboard, exécutez :


docker ps -a | findstr eventhubs

docker restart [NOM_DU_CONTENEUR_EVENTHUBS]


Le nom du conteneur change à chaque démarrage — utilisez la première commande pour le trouver.



## Émulateurs utilisés

Tous les services Azure tournent localement via Docker — aucun compte Azure n'est requis pour lancer l'application.

CosmosDB utilise l'image azure-cosmos-emulator:stable pour la persistance NoSQL des Posts et Comments.
Service Bus utilise l'image servicebus-emulator:2.0.0 et expose deux files : image-resize et content-validation.
Storage utilise l'image azurite:3.35.0 pour les conteneurs Blob unvalidated, validated et eh-checkpoints.
Event Hubs utilise l'image eventhubs-emulator:2.2.0 avec le hub cosmosynceventhub.



## Variables d'environnement sensibles

Aucune variable d'environnement Azure réelle n'est nécessaire pour lancer l'application en local — tous les services utilisent des émulateurs Docker.

Pour le worker de modération de contenu (Worker.Content), si vous souhaitez utiliser Azure AI Content Safety réel, configurez les variables suivantes via les user secrets de l'AppHost :


cd Devoir4.AppHost
dotnet user-secrets set "Parameters:ContentSafetyEndpoint" "<votre-endpoint>"

dotnet user-secrets set "Parameters:ContentSafetyApiKey" "<votre-clé-api>"



## Choix de clés de partition CosmosDB

Les conteneurs CosmosDB utilisent les clés de partition suivantes.
Pour le conteneur Posts, la clé de partition est /id. Chaque post est ainsi sa propre partition, ce qui permet des lectures ponctuelles via FindAsync(id) sans requête cross-partition.
Pour le conteneur Comments, la clé de partition est /postId. Tous les commentaires d'un même post se retrouvent dans la même partition, ce qui rend les requêtes groupées par post efficaces.


## Types d'événements Event Hub (CosmosSync)

Tous les événements sont sérialisés en JSON et envoyés vers le hub `cosmosynceventhub`. Le worker CosmosSync les consomme et applique les modifications dans CosmosDB.

Les événements publiés vers le hub cosmosynceventhub sont les suivants.
PostCreated signale la création d'un post dans CosmosDB. PostLikeIncremented et PostDislikeIncremented signalent l'incrémentation des compteurs like et dislike d'un post. PostContentModerated transmet le résultat de modération d'image (approuvé ou refusé).
CommentCreated signale la création d'un commentaire dans CosmosDB. CommentLikeIncremented et CommentDislikeIncremented signalent l'incrémentation des compteurs like et dislike d'un commentaire. CommentContentModerated transmet le résultat de modération de texte (approuvé ou refusé). 


## Architecture des workers

**Worker.Image** consomme la file `image-resize` de Service Bus, télécharge le blob depuis le conteneur `unvalidated`, redimensionne l'image , puis envoie un message vers la file `content-validation`.

**Worker.Content** consomme la file `content-validation`, appelle Azure AI Content Safety pour analyser texte et images, puis publie des événements vers Event Hubs selon le résultat de modération.

**Worker.CosmosSync** consomme le hub `cosmosynceventhub` via Event Hubs, désérialise chaque événement et applique la modification correspondante dans CosmosDB via le SDK direct.



## Tests d'intégration

Les tests démarrent l'AppHost Aspire complet et vérifient les scénarios suivants :

- `GET /api/posts` retourne HTTP 200
- `GET /api/posts` retourne une liste JSON
- `GET /health` retourne HTTP 200
- `GET /api/posts/{id-inexistant}` retourne HTTP 404
- Page `/Posts` du frontend retourne HTTP 200


cd Devoir4.Tests
dotnet test
