using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace UserApi.Helper;

// Server-side publishers must use IHubContext and address an authenticated user/group.
// Client-invokable OTP broadcasting is intentionally forbidden.
[Authorize]
public sealed class NotificationHub : Hub;
