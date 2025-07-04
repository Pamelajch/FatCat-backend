using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_backend.Models;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AdminsReviewReportsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public AdminsReviewReportsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/ReviewReports
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReviewReport>>> GetReviewReports()
        {
            return await _context.ReviewReports.ToListAsync();
        }

        // GET: api/ReviewReports/5
        [HttpGet("{id}")]
        public async Task<ActionResult<ReviewReport>> GetReviewReport(int id)
        {
            var reviewReport = await _context.ReviewReports.FindAsync(id);

            if (reviewReport == null)
            {
                return NotFound();
            }

            return reviewReport;
        }

        // PUT: api/ReviewReports/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutReviewReport(int id, ReviewReport reviewReport)
        {
            if (id != reviewReport.ReportId)
            {
                return BadRequest();
            }

            _context.Entry(reviewReport).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ReviewReportExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        // POST: api/ReviewReports
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<ReviewReport>> PostReviewReport(ReviewReport reviewReport)
        {
            _context.ReviewReports.Add(reviewReport);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetReviewReport", new { id = reviewReport.ReportId }, reviewReport);
        }

        // DELETE: api/ReviewReports/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteReviewReport(int id)
        {
            var reviewReport = await _context.ReviewReports.FindAsync(id);
            if (reviewReport == null)
            {
                return NotFound();
            }

            _context.ReviewReports.Remove(reviewReport);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ReviewReportExists(int id)
        {
            return _context.ReviewReports.Any(e => e.ReportId == id);
        }
    }
}
