using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;
using UserApi.Data;

namespace UserApi.Controllers
{
   [ApiController]
   [Authorize(Roles = "Admin")]
   public class JobController : ControllerBase
   {
       private readonly ApiDbContext _appDbContext;
       private readonly IBackgroundJobClient _backgroundJobClient;
       private readonly ILogger<JobController> _logger;

       // Inject both the main ApplicationDbContext and IBackgroundJobClient for Hangfire
       public JobController(
           ApiDbContext appDbContext,
           IBackgroundJobClient backgroundJobClient,
           ILogger<JobController> logger)
       {
           _appDbContext = appDbContext;
           _backgroundJobClient = backgroundJobClient;
           _logger = logger;
       }

       [HttpPost]
       [Route("schedule-job")]
       public IActionResult ScheduleJob([FromBody] JobRequest jobRequest)
       {
           // Validate the request
           if (jobRequest == null || string.IsNullOrEmpty(jobRequest.UserId))
           {
               return BadRequest("Invalid job request.");
           }

           // Find the user in the database
           var user = _appDbContext.Users.FirstOrDefault(u => u.Id == jobRequest.UserId);
           if (user == null)
           {
               return NotFound("User not found.");
           }

           try
           {
               // Save the JobRequest to the database
               _appDbContext.JobRequests.Add(jobRequest);
               _appDbContext.SaveChanges();

               // Schedule a Hangfire background job
               var jobId = _backgroundJobClient.Enqueue(() => ProcessJob(jobRequest.UserId, jobRequest.NotifyTime, jobRequest.TransactionTime));

               return Ok(new { message = "Job scheduled and saved to database.", jobId });
           }
           catch (Exception ex)
           {
               _logger.LogError(ex, "Failed to schedule job request for user {UserId}", jobRequest.UserId);
               return StatusCode(500, "An error occurred while processing the job.");
           }
       }

       // Background job method
       [NonAction]
       public void ProcessJob(string userId, DateTime notifyTime, DateTime transactionTime)
       {
           _logger.LogInformation(
               "Processing scheduled job for user {UserId}. Notify at {NotifyTime}, transaction at {TransactionTime}",
               userId,
               notifyTime,
               transactionTime);
       }

   }
}
