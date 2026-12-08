using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Domain.Services;
using Xunit;

namespace StudentFeeLedger.Tests.Unit;

public sealed class AdmissionFeeCalculatorTests
{
    [Fact]
    public void Calculate_ZeroPercentDiscount_AllocatesZeroDiscountAndFullPayable()
    {
        var courses = new[]
        {
            new CourseFeeInput(1, "Frontend", 12000),
            new CourseFeeInput(2, "Backend", 15000)
        };

        var result = AdmissionFeeCalculator.Calculate(courses, 0m);

        Assert.Equal(27000L, result.TotalFee);
        Assert.Equal(0m, result.DiscountPercent);
        Assert.Equal(0L, result.TotalDiscount);
        Assert.Equal(27000L, result.TotalPayable);
        Assert.All(result.Courses, c =>
        {
            Assert.Equal(0L, c.AllocatedDiscount);
            Assert.Equal(c.Fee, c.PayableAmount);
        });
    }

    [Fact]
    public void Calculate_HundredPercentDiscount_MakesTotalAndCoursePayablesZero()
    {
        var courses = new[]
        {
            new CourseFeeInput(1, "Frontend", 12000),
            new CourseFeeInput(2, "Backend", 15000),
            new CourseFeeInput(3, "Database", 8000)
        };

        var result = AdmissionFeeCalculator.Calculate(courses, 100m);

        Assert.Equal(35000L, result.TotalFee);
        Assert.Equal(35000L, result.TotalDiscount);
        Assert.Equal(0L, result.TotalPayable);
        Assert.Equal(result.TotalDiscount, result.Courses.Sum(c => c.AllocatedDiscount));
        Assert.Equal(0L, result.Courses.Sum(c => c.PayableAmount));
    }

    [Fact]
    public void Calculate_HalfTakaDiscount_RoundsAwayFromZero()
    {
        // 8750 * 1 / 100 = 87.5 -> AwayFromZero = 88
        var courses = new[]
        {
            new CourseFeeInput(1, "Course A", 3500),
            new CourseFeeInput(2, "Course B", 3500),
            new CourseFeeInput(3, "Course C", 1750)
        };

        var result = AdmissionFeeCalculator.Calculate(courses, 1m);

        Assert.Equal(8750L, result.TotalFee);
        Assert.Equal(88L, result.TotalDiscount);
        Assert.Equal(8662L, result.TotalPayable);
        Assert.Equal(result.TotalDiscount, result.Courses.Sum(c => c.AllocatedDiscount));
        Assert.Equal(result.TotalPayable, result.Courses.Sum(c => c.PayableAmount));
    }

    [Fact]
    public void Calculate_LargestRemainder_DistributesRemainderCorrectly()
    {
        // 1000 * 10 / 100 = 100 total discount across 3 equal courses (33.333... each)
        // Base = 33 each (sum = 99), remainder = 1 -> equal remainder & fee -> lowest courseId (id=10) gets +1 -> 34
        var courses = new[]
        {
            new CourseFeeInput(30, "C3", 1000),
            new CourseFeeInput(10, "C1", 1000),
            new CourseFeeInput(20, "C2", 1000)
        };

        var exactResult = AdmissionFeeCalculator.Calculate(courses, 10m);
        Assert.Equal(3000L, exactResult.TotalFee);
        Assert.Equal(300L, exactResult.TotalDiscount);
        Assert.Equal(2700L, exactResult.TotalPayable);

        // 3000 * 10.05% = 301.5 -> 302; base = 100 each (sum 300), remaining = 2
        // Equal remainders and equal fees -> lowest IDs (10 and 20) get +1 -> 101, 101, 100
        var fractionalResult = AdmissionFeeCalculator.Calculate(courses, 10.05m);
        Assert.Equal(302L, fractionalResult.TotalDiscount);
        Assert.Equal(101L, fractionalResult.Courses.Single(c => c.CourseId == 10).AllocatedDiscount);
        Assert.Equal(101L, fractionalResult.Courses.Single(c => c.CourseId == 20).AllocatedDiscount);
        Assert.Equal(100L, fractionalResult.Courses.Single(c => c.CourseId == 30).AllocatedDiscount);
        Assert.Equal(302L, fractionalResult.Courses.Sum(c => c.AllocatedDiscount));
        Assert.Equal(2698L, fractionalResult.Courses.Sum(c => c.PayableAmount));
    }

    [Fact]
    public void Calculate_EqualRemainderTieBreak_PrefersLargerFeeThenLowerCourseId()
    {
        // Worked example from docs/DATABASE.md:
        // Fees: 1500 (id=5), 1500 (id=2), 2000 (id=9); Total=5000; Discount=3.55% -> 177.5 -> 178
        // Base: id=9 -> 71 (rem 1000), id=5 -> 53 (rem 2000), id=2 -> 53 (rem 2000); remaining=1 -> id=2 gets +1 -> 54
        var courses = new[]
        {
            new CourseFeeInput(5, "Course A", 1500),
            new CourseFeeInput(9, "Course C", 2000),
            new CourseFeeInput(2, "Course B", 1500)
        };

        var result = AdmissionFeeCalculator.Calculate(courses, 3.55m);

        Assert.Equal(5000L, result.TotalFee);
        Assert.Equal(178L, result.TotalDiscount);
        Assert.Equal(4822L, result.TotalPayable);
        Assert.Equal(54L, result.Courses.Single(c => c.CourseId == 2).AllocatedDiscount);
        Assert.Equal(53L, result.Courses.Single(c => c.CourseId == 5).AllocatedDiscount);
        Assert.Equal(71L, result.Courses.Single(c => c.CourseId == 9).AllocatedDiscount);
        Assert.Equal(result.TotalDiscount, result.Courses.Sum(c => c.AllocatedDiscount));
        Assert.Equal(result.TotalPayable, result.Courses.Sum(c => c.PayableAmount));

        // Now test equal remainder where one has a LARGER fee:
        // Total fee = 10000: Course 1 (id=1, fee=2000), Course 2 (id=2, fee=6000), Course 3 (id=3, fee=2000)
        // Suppose discount = 0.05% -> 10000 * 0.05% = 5.
        // N_1 = 5*2000=10000 -> base=1, rem=0; N_2 = 5*6000=30000 -> base=3, rem=0
        // Better: Total fee = 10000 with fees 3000 (id=1), 7000 (id=2) -> at discount 1.01% = 101:
        //Wait: 101 * 3000 = 303000 (base 30, rem 3000), 101 * 7000 = 707000 (base 70, rem 7000) -> different remainders.
        // For EQUAL remainders with DIFFERENT fees: if D is odd and fees are 1000 (id=1), 3000 (id=2), total=4000:
        // D = 2 -> 2*1000=2000 (base 0, rem 2000), 2*3000=6000 (base 1, rem 2000)!
        // Total=4000, p=0.05% -> 4000 * 0.05% = 2! Remaining = 2 - 1 = 1!
        // Both have EXACT remainder 2000/4000 (0.5)! Tie-break 1 = larger fee first -> id=2 (fee 3000) beats id=1 (fee 1000)!
        var tieFeeCourses = new[]
        {
            new CourseFeeInput(1, "Small", 1000),
            new CourseFeeInput(2, "Large", 3000)
        };
        var tieFeeResult = AdmissionFeeCalculator.Calculate(tieFeeCourses, 0.05m);
        Assert.Equal(2L, tieFeeResult.TotalDiscount);
        Assert.Equal(0L, tieFeeResult.Courses.Single(c => c.CourseId == 1).AllocatedDiscount);
        Assert.Equal(2L, tieFeeResult.Courses.Single(c => c.CourseId == 2).AllocatedDiscount);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public void Calculate_InvalidDiscountPercent_ThrowsValidationException(decimal invalidDiscount)
    {
        var courses = new[] { new CourseFeeInput(1, "Frontend", 10000) };

        Assert.Throws<ValidationAppException>(() =>
            AdmissionFeeCalculator.Calculate(courses, invalidDiscount));
    }

    [Fact]
    public void Calculate_DeterministicRegardlessOfInputOrder()
    {
        var orderA = new[]
        {
            new CourseFeeInput(1, "A", 3333),
            new CourseFeeInput(2, "B", 6667),
            new CourseFeeInput(3, "C", 5000)
        };
        var orderB = new[]
        {
            new CourseFeeInput(3, "C", 5000),
            new CourseFeeInput(1, "A", 3333),
            new CourseFeeInput(2, "B", 6667)
        };

        var resA = AdmissionFeeCalculator.Calculate(orderA, 13.75m);
        var resB = AdmissionFeeCalculator.Calculate(orderB, 13.75m);

        Assert.Equal(resA.TotalDiscount, resB.TotalDiscount);
        Assert.Equal(resA.TotalPayable, resB.TotalPayable);
        Assert.Equal(resA.Courses, resB.Courses);
    }
}
