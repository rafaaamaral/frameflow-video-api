using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FrameFlow.Video.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoProcessingMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CodigoErro",
                table: "Video",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DataFimProcessamento",
                table: "Video",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DataInicioProcessamento",
                table: "Video",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MensagemErro",
                table: "Video",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StorageKeyZip",
                table: "Video",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TamanhoZipBytes",
                table: "Video",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalFrames",
                table: "Video",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CodigoErro",
                table: "Video");

            migrationBuilder.DropColumn(
                name: "DataFimProcessamento",
                table: "Video");

            migrationBuilder.DropColumn(
                name: "DataInicioProcessamento",
                table: "Video");

            migrationBuilder.DropColumn(
                name: "MensagemErro",
                table: "Video");

            migrationBuilder.DropColumn(
                name: "StorageKeyZip",
                table: "Video");

            migrationBuilder.DropColumn(
                name: "TamanhoZipBytes",
                table: "Video");

            migrationBuilder.DropColumn(
                name: "TotalFrames",
                table: "Video");
        }
    }
}
