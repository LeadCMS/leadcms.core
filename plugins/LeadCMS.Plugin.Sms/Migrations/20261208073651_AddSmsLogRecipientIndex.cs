using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeadCMS.Plugin.Sms.Migrations
{
    /// <inheritdoc />
    public partial class AddSmsLogRecipientIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_sms_log_recipient_id",
                table: "sms_log",
                columns: new[] { "recipient", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sms_log_recipient_id",
                table: "sms_log");
        }
    }
}
