using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Domain.Services;

public sealed record CourseFeeInput(long CourseId, string CourseName, long Fee);

public sealed record CourseFeeAllocation(
    long CourseId,
    string CourseName,
    long Fee,
    long AllocatedDiscount,
    long PayableAmount);

public sealed record AdmissionFeeCalculationResult(
    long TotalFee,
    decimal DiscountPercent,
    long TotalDiscount,
    long TotalPayable,
    IReadOnlyList<CourseFeeAllocation> Courses);

/// <summary>
/// Pure financial calculator for enrollment totals and deterministic
/// largest-remainder course discount allocation. Uses integer and decimal arithmetic only.
/// </summary>
public static class AdmissionFeeCalculator
{
    public static AdmissionFeeCalculationResult Calculate(
        IReadOnlyList<CourseFeeInput> courses,
        decimal discountPercent)
    {
        if (courses is null || courses.Count == 0)
        {
            throw new ValidationAppException("VALIDATION_ERROR", "At least one course must be selected.");
        }

        if (discountPercent < 0m || discountPercent > 100m || decimal.Round(discountPercent, 2) != discountPercent)
        {
            throw new ValidationAppException(
                "VALIDATION_ERROR",
                "Discount percent must be between 0 and 100 with at most two decimal places.");
        }

        var normalizedDiscountPercent = decimal.Round(discountPercent, 2);

        checked
        {
            long totalFee = 0;
            foreach (var course in courses)
            {
                if (course.Fee <= 0)
                {
                    throw new ValidationAppException("VALIDATION_ERROR", "Course fee must be positive.");
                }

                totalFee += course.Fee;
            }

            decimal rawDiscount = totalFee * normalizedDiscountPercent / 100m;
            long totalDiscount = (long)Math.Round(rawDiscount, 0, MidpointRounding.AwayFromZero);
            long totalPayable = totalFee - totalDiscount;

            var working = new List<WorkingAllocation>(courses.Count);
            long allocatedSum = 0;

            foreach (var course in courses)
            {
                Int128 numerator = (Int128)totalDiscount * course.Fee;
                long baseDiscount = (long)(numerator / totalFee);
                Int128 remainderNumerator = numerator % totalFee;

                allocatedSum += baseDiscount;
                working.Add(new WorkingAllocation(
                    course.CourseId,
                    course.CourseName,
                    course.Fee,
                    baseDiscount,
                    remainderNumerator));
            }

            long remaining = totalDiscount - allocatedSum;

            if (remaining > 0)
            {
                // Deterministic tie-break:
                // 1. Largest fractional remainder (exact numerator over common denominator totalFee)
                // 2. Larger course fee first
                // 3. Lower course ID first
                var distributionOrder = working
                    .OrderByDescending(w => w.RemainderNumerator)
                    .ThenByDescending(w => w.Fee)
                    .ThenBy(w => w.CourseId)
                    .ToList();

                for (var i = 0; i < remaining; i++)
                {
                    distributionOrder[i].AllocatedDiscount += 1;
                }
            }

            var finalized = working
                .OrderBy(w => w.CourseId)
                .Select(w => new CourseFeeAllocation(
                    w.CourseId,
                    w.CourseName,
                    w.Fee,
                    w.AllocatedDiscount,
                    w.Fee - w.AllocatedDiscount))
                .ToList();

            return new AdmissionFeeCalculationResult(
                totalFee,
                normalizedDiscountPercent,
                totalDiscount,
                totalPayable,
                finalized);
        }
    }

    private sealed class WorkingAllocation
    {
        public WorkingAllocation(
            long courseId,
            string courseName,
            long fee,
            long allocatedDiscount,
            Int128 remainderNumerator)
        {
            CourseId = courseId;
            CourseName = courseName;
            Fee = fee;
            AllocatedDiscount = allocatedDiscount;
            RemainderNumerator = remainderNumerator;
        }

        public long CourseId { get; }
        public string CourseName { get; }
        public long Fee { get; }
        public long AllocatedDiscount { get; set; }
        public Int128 RemainderNumerator { get; }
    }
}
