using Dapper;
using StackDuel.Server.Features.Users.Domain.ValueObjects;
using StackDuel.Server.Features.Users.Persistence;

[module: DapperAot]
[module: TypeHandler(typeof(Username), typeof(UsernameHandler))]
[module: TypeHandler(typeof(Bio), typeof(BioHandler))]
[module: TypeHandler(typeof(ImageUrl), typeof(ImageUrlHandler))]
