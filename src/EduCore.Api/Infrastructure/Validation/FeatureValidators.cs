using EduCore.Contracts.Academic;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Finance;
using EduCore.Contracts.Learning;
using FluentValidation;

namespace EduCore.Api.Infrastructure.Validation;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

public sealed class ActivateStudentRequestValidator : AbstractValidator<ActivateStudentRequest>
{
    public ActivateStudentRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(12).MaximumLength(256);
    }
}

public sealed class StudentTokenLoginRequestValidator : AbstractValidator<StudentTokenLoginRequest>
{
    public StudentTokenLoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

public sealed class WelcomeSignupRequestValidator : AbstractValidator<WelcomeSignupRequest>
{
    public WelcomeSignupRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(12).MaximumLength(256);
        RuleFor(x => x.WorkspaceName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(32);
    }
}

public sealed class CreateStudentRequestValidator : AbstractValidator<CreateStudentRequest>
{
    public CreateStudentRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.GroupId).NotEmpty();
    }
}

public sealed class AskAiRequestValidator : AbstractValidator<AskAiRequest>
{
    public AskAiRequestValidator()
    {
        RuleFor(x => x.Question).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.SourceMaterial).MaximumLength(100_000);
        RuleFor(x => x.Subject).MaximumLength(200);
    }
}

public sealed class AttachFileTextRequestValidator : AbstractValidator<AttachFileTextRequest>
{
    public AttachFileTextRequestValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MaximumLength(100_000);
    }
}

public sealed class CreateAiExamRequestValidator : AbstractValidator<CreateAiExamRequest>
{
    public CreateAiExamRequestValidator()
    {
        RuleFor(x => x.GroupId).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Topic).NotEmpty().MaximumLength(200);
        RuleFor(x => x.QuestionCount).InclusiveBetween(1, 100);
        RuleFor(x => x.TotalMarks).GreaterThan(0).LessThanOrEqualTo(1000);
        RuleFor(x => x.Instructions).MaximumLength(4000);
        RuleFor(x => x.SourceMaterial).MaximumLength(100_000);
    }
}

public sealed class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Method).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Allocations).NotEmpty();
    }
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
    }
}

public sealed class TransferStudentRequestValidator : AbstractValidator<TransferStudentRequest>
{
    public TransferStudentRequestValidator()
    {
        RuleFor(x => x.ToGroupId).NotEmpty();
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(12).MaximumLength(256);
    }
}
