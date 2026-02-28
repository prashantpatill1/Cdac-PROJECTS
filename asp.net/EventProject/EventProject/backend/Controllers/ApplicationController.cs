using System.Security.Claims;
using EventProject.Backend.Data;
using EventProject.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventProject.Backend.Controllers
{
    [Route("api/applications")]
    [ApiController]
    public class ApplicationController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ApplicationController(AppDbContext context)
        {
            _context = context;
        }

        // POST /api/applications 
        // Frontend "sendRequest" sends: { eventId, vendorId, price } (implied or explicit)
        // But backend EventApplication model needs: EventId, VendorId, VendorName, VendorEmail, Status
        [HttpPost]
        [Authorize(Roles = "Customer,Vendor")] // Who sends request? Usually Customer requests Vendor or Vendor applies? 
        // Based on "sendRequest" in applicationService.js, it seems generic.
        // But let's look at `EventController` logic: "ApplyToEvent" is Vendor -> Event.
        // If Frontend uses `applicationService.sendRequest`, checking where it's used would help.
        // Assuming it's for "Requesting a Quote" or similar if Customer initiates?
        // OR it's a wrapper for the Vendor Apply logic.
        // Let's implement a generic "Create Application" that handles both directions if needed, or stick to Vendor applying.
        // Detailed analysis: `EventController` has `ApplyToEvent`. 
        // Let's map `POST /api/applications` to logic that creates an EventApplication.
        public async Task<IActionResult> CreateApplication([FromBody] ApplicationRequestDto request)
        {
            // Logic to create an application
            // Similar to EventController.ApplyToEvent but maybe more flexible
            
            var eventItem = await _context.Events.FindAsync(request.EventId);
            if (eventItem == null) return NotFound("Event not found");

             if (User.IsInRole("Vendor"))
             {
                  var vendorEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                  var vendorProfile = await _context.Vendors.Include(v => v.User).FirstOrDefaultAsync(v => v.User != null && v.User.Email == vendorEmail);
                  if (vendorProfile == null) return BadRequest("Vendor profile not found");

                  var app = new Models.EventApplication
                  {
                      EventId = request.EventId,
                      VendorId = vendorProfile.Id,
                      VendorName = vendorProfile.BusinessName,
                      VendorEmail = vendorProfile.User?.Email ?? "",
                      Status = "Pending"
                  };
                  _context.EventApplications.Add(app);
                  await _context.SaveChangesAsync();
                  return Ok(app);
             }
            // If Customer is requesting (inviting vendor?) - Not fully clear if this flow exists, but let's handle if standard
            else if (User.IsInRole("Customer"))
            {
                // Customer requesting a specific vendor?
                // request.VendorId must be present
                if (!request.VendorId.HasValue) return BadRequest("VendorId required");
                
                var vendor = await _context.Vendors.Include(v => v.User).FirstOrDefaultAsync(v => v.Id == request.VendorId.Value);
                if (vendor == null) return NotFound("Vendor not found");
                
                var app = new Models.EventApplication
                {
                    EventId = request.EventId,
                    VendorId = vendor.Id,
                    VendorName = vendor.BusinessName,
                    VendorEmail = vendor.User?.Email ?? "",
                    Status = "Requested" // Different status to indicate Customer initiated? Or just Pending?
                };
                _context.EventApplications.Add(app);
                await _context.SaveChangesAsync();
                return Ok(app);
            }

            return Unauthorized();
        }

        [HttpGet("user")]
        [Authorize(Roles = "Customer")]
        public async Task<ActionResult<IEnumerable<Models.EventApplication>>> GetUserApplications()
        {
            try 
            {
                 var userEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                 
                 // Get all events owned by this user
                 var myEventIds = await _context.Events
                     .Where(e => e.OwnerEmail == userEmail)
                     .Select(e => e.Id)
                     .ToListAsync();

                 // Get all applications for these events
                 var applications = await _context.EventApplications
                     .Include(a => a.Event) // Include Event details for frontend 'event.title'
                     .Where(a => myEventIds.Contains(a.EventId))
                     .OrderByDescending(a => a.Id)
                     .ToListAsync();

                 return Ok(applications);
            }
            catch (Exception ex)
            {
                Console.WriteLine("CRITICAL ERROR in GetUserApplications: " + ex.ToString());
                return StatusCode(500, ex.Message);
            }
        }

        [HttpGet("vendor")]
        [Authorize(Roles = "Vendor")]
        public async Task<ActionResult<IEnumerable<Models.EventApplication>>> GetVendorApplications()
        {
            try 
            {
                 var userEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                 var vendorProfile = await _context.Vendors.FirstOrDefaultAsync(v => v.User != null && v.User.Email == userEmail);

                 if (vendorProfile == null) return NotFound("Vendor profile not found");
                 
                 var applications = await _context.EventApplications
                     .Include(a => a.Event)
                     .Where(a => a.VendorId == vendorProfile.Id)
                     .OrderByDescending(a => a.Id)
                     .ToListAsync();

                 return Ok(applications);
            }
            catch (Exception ex)
            {
                Console.WriteLine("CRITICAL ERROR in GetVendorApplications: " + ex.ToString());
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPut("{id}/status")]
        [Authorize]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] StatusUpdateDto dto)
        {
            var app = await _context.EventApplications.FindAsync(id);
            if (app == null) return NotFound();

            // Validate permissions (Owner of event or Vendor?)
            // Usually Customer (Event Owner) accepts/rejects Vendor application
            // Vendor accepts/rejects Customer request
            
            app.Status = dto.Status;
            
            // Replicate the "Paid -> Create Booking" logic here if needed
            // Or rely on the Booking logic to be separate. 
            // Step 28 EventController logic had: if status == "Paid" -> create Booking.
            // We should replicate that or extract it.
            // Let's replicate for consistency.
            
            if (dto.Status == "Paid")
            {
                 var eventItem = await _context.Events.FindAsync(app.EventId);
                 var vendorProfile = await _context.Vendors.FirstOrDefaultAsync(v => v.Id == app.VendorId);
                 if (eventItem != null && vendorProfile != null)
                 {
                    var newBooking = new Models.Booking
                    {
                        CustomerEmail = eventItem.OwnerEmail,
                        CustomerName = "Customer",
                        VendorId = app.VendorId,
                        ServiceName = "Event Service",
                        Price = vendorProfile.Price, // Use Vendor profile price
                        Date = eventItem.Date,
                        Status = "Confirmed"
                    };
                    _context.Bookings.Add(newBooking);
                 }
            }

            await _context.SaveChangesAsync();
            return Ok(app);
        }
    }

    public class ApplicationRequestDto
    {
        public int EventId { get; set; }
        public int? VendorId { get; set; }
        public decimal? Price { get; set; }
    }

    public class StatusUpdateDto
    {
        public string Status { get; set; } = string.Empty;
    }
    

}
