var builder = DistributedApplication.CreateBuilder(args);

// CosmosDB
var cosmosdb = builder.AddAzureCosmosDB("cosmos")
    .RunAsEmulator()
    .AddCosmosDatabase("ApplicationDB");

// Service Bus
var messaging = builder.AddAzureServiceBus("servicebus")
    .RunAsEmulator();
messaging.AddServiceBusQueue("image-resize", "image-resize");
var contentQueue = messaging.AddServiceBusQueue("content-validation", "content-validation");

// Storage
var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator();
var blobs = storage.AddBlobs("blobs");
storage.AddBlobContainer("unvalidated", "unvalidated");
storage.AddBlobContainer("validated", "validated");
storage.AddBlobContainer("eh-checkpoints", "eh-checkpoints");

// Event Hubs
var eventHubs = builder.AddAzureEventHubs("eventhubs")
    .RunAsEmulator();
eventHubs.AddHub("cosmosynceventhub", "cosmosynceventhub");

// API
var apiService = builder.AddProject<Projects.Devoir4_ApiService>("apiservice")
    .WithReference(cosmosdb)
    .WithReference(messaging)
    .WithReference(blobs)
    .WithReference(eventHubs)
    .WaitFor(cosmosdb)
    .WaitFor(messaging)
    .WaitFor(storage)
    .WaitFor(eventHubs);

// Web
builder.AddProject<Projects.Devoir4_Web>("webfrontend")
    .WithExternalHttpEndpoints()
    .WithReference(apiService)
    .WaitFor(apiService);

// Workers
builder.AddProject<Projects.Worker_Image>("worker-image")
    .WithReference(messaging)
    .WithReference(blobs)
    .WaitFor(messaging)
    .WaitFor(storage);

builder.AddProject<Projects.Worker_Content>("worker-content")
    .WithReference(messaging)
    .WithReference(contentQueue)
    .WithReference(blobs)
    .WithReference(eventHubs)
    .WaitFor(messaging)
    .WaitFor(storage)
    .WaitFor(eventHubs);

builder.AddProject<Projects.Worker_CosmosSync>("worker-cosmossync")
    .WithReference(cosmosdb)
    .WithReference(eventHubs)
    .WithReference(blobs)
    .WaitFor(cosmosdb)
    .WaitFor(eventHubs)
    .WaitFor(storage);

builder.Build().Run();