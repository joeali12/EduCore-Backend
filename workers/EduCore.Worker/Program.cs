using EduCore.Infrastructure;
using EduCore.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddEduCoreInfrastructure(builder.Configuration);
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
