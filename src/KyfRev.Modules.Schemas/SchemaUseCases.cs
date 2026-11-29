using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;

namespace KyfRev.Modules.Schemas;

/// <summary>
/// Cas d'usage du module Schémas réseau. Un schéma ne s'efface pas : retirer son bloc d'une fiche ne le touche pas, et
/// « supprimer » un schéma le range dans une corbeille d'où il se restaure.
/// </summary>
/// <param name="host">Le coffre ouvert.</param>
/// <param name="time">L'heure du poste, qui date une configuration jointe ; celle de Windows sans rien d'autre.</param>
public sealed class SchemaUseCases(VaultHost host, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Les schémas du coffre, par titre, avec les fiches qui les insèrent.</summary>
    [ZeroXCommand("schemas")]
    public Outcome<IReadOnlyList<SchemaSummary>> Schemas() => host.Use(vault => vault.Schemas());

    /// <summary>Les schémas archivés et ceux de la corbeille.</summary>
    public Outcome<IReadOnlyList<SchemaSummary>> Aside() => host.Use(vault => vault.SchemasAside());

    /// <summary>Archive un schéma, le met à la corbeille, ou le remet dans la liste.</summary>
    public Outcome<bool> Move(string id, SchemaPlace place) => host.Use(vault =>
    {
        vault.MoveSchema(id, place);
        return true;
    });

    /// <summary>Lit un schéma.</summary>
    [ZeroXCommand("lire_schema")]
    public Outcome<SchemaDocument> Read(string id) => host.Use(vault => vault.ReadSchema(id));

    /// <summary>Crée un schéma (nouveau, importé) : vérifié, il reçoit un identifiant neuf.</summary>
    [ZeroXCommand("creer_schema")]
    public Outcome<SchemaDocument> Create(string text) => host.Use(vault => vault.CreateSchema(text));

    /// <summary>Enregistre un schéma, s'il est toujours celui qui a été lu ; sinon, rend ce qu'il est devenu.</summary>
    [ZeroXCommand("enregistrer_schema")]
    public Outcome<SaveResult> Save(string id, string text, string fingerprint) => host.Use(vault => vault.SaveSchema(id, text, fingerprint));

    /// <summary>Copie indépendante d'un schéma.</summary>
    [ZeroXCommand("dupliquer_schema")]
    public Outcome<SchemaDocument> Duplicate(string id) => host.Use(vault => vault.DuplicateSchema(id));

    /// <summary>Écrit un export hors du coffre, sans rien écraser ; rend le fichier créé.</summary>
    /// <param name="folder">Le dossier choisi.</param>
    /// <param name="name">Le nom voulu, extension comprise.</param>
    /// <param name="content">Le contenu.</param>
    [ZeroXCommand("exporter_schema")]
    public Outcome<string> Export(string folder, string name, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(name);
        var dot = name.LastIndexOf('.');
        var (stem, extension) = dot < 0 ? (name, string.Empty) : (name[..dot], name[(dot + 1)..]);
        return host.Use(vault => vault.ExportSchema(folder, stem, extension, content));
    }

    /// <summary>Écrit la page web d'un dossier technique (35A) hors du coffre, sans rien écraser ; rend le fichier créé.</summary>
    /// <param name="folder">Le dossier choisi.</param>
    /// <param name="title">Le titre du dossier.</param>
    /// <param name="html">La page, images intégrées.</param>
    public Outcome<string> ExportDossierPage(string folder, string title, byte[] html) =>
        host.Use(vault => vault.ExportSchemaPage(folder, title, html));

    /// <summary>
    /// Écrit un dossier technique en Markdown (35A) dans un nouveau dossier, hors du coffre : le texte et ses images ; rend le
    /// dossier créé.
    /// </summary>
    /// <param name="folder">Le dossier choisi.</param>
    /// <param name="title">Le titre du dossier.</param>
    /// <param name="markdown">Le texte.</param>
    /// <param name="images">Les images PNG, par chemin relatif.</param>
    public Outcome<string> ExportDossier(string folder, string title, string markdown, IReadOnlyList<KeyValuePair<string, byte[]>> images) =>
        host.Use(vault => vault.ExportSchemaDossier(folder, title, markdown, images));

    /// <summary>Lit un fichier choisi pour l'import : rien n'est écrit dans le coffre.</summary>
    [ZeroXCommand("lire_import_schema")]
    public Outcome<string> ReadImport(string path) => host.Use(vault => vault.ReadSchemaToImport(path));

    /// <summary>Les modèles de schéma de l'utilisateur (« Mes modèles »), par nom.</summary>
    public Outcome<IReadOnlyList<SchemaDocument>> Templates() => host.Use(vault => vault.SchemaTemplates());

    /// <summary>Enregistre un modèle de schéma : vérifié, il reçoit un identifiant neuf.</summary>
    public Outcome<SchemaDocument> CreateTemplate(string text) => host.Use(vault => vault.CreateSchemaTemplate(text));

    /// <summary>Retire un modèle de schéma : son fichier est rangé à part, rien n'est effacé.</summary>
    public Outcome<bool> SetTemplateAside(string id) => host.Use(vault =>
    {
        vault.SetSchemaTemplateAside(id);
        return true;
    });

    /// <summary>Les configurations jointes à un équipement d'un schéma, la plus récente d'abord.</summary>
    public Outcome<IReadOnlyList<SchemaConfig>> Configs(string schemaId, string deviceId) => host.Use(vault => vault.SchemaConfigs(schemaId, deviceId));

    /// <summary>Joint une configuration à un équipement, datée de maintenant ; rien n'est remplacé.</summary>
    /// <param name="schemaId">Le schéma.</param>
    /// <param name="deviceId">L'équipement.</param>
    /// <param name="label">Ce que c'est (« running-config »).</param>
    /// <param name="origin">D'où elle vient : <c>importee</c>, <c>collee</c> ou <c>jointe</c>.</param>
    /// <param name="text">Son texte.</param>
    public Outcome<SchemaConfig> AttachConfig(string schemaId, string deviceId, string label, string origin, string text) =>
        host.Use(vault => vault.AttachSchemaConfig(schemaId, deviceId, label, origin, text, _time.GetLocalNow().DateTime));

    /// <summary>Joint un fichier texte choisi comme configuration : son nom (sans extension) dit ce qu'il est.</summary>
    /// <param name="schemaId">Le schéma.</param>
    /// <param name="deviceId">L'équipement.</param>
    /// <param name="path">Le fichier, hors du coffre.</param>
    public Outcome<SchemaConfig> AttachConfigFile(string schemaId, string deviceId, string path) => host.Use(vault =>
        vault.AttachSchemaConfig(schemaId, deviceId, Path.GetFileNameWithoutExtension(path), "jointe", vault.ReadConfigToAttach(path), _time.GetLocalNow().DateTime));

    /// <summary>Le texte d'une configuration jointe.</summary>
    public Outcome<string> ReadConfig(string schemaId, string deviceId, string name) => host.Use(vault => vault.ReadSchemaConfig(schemaId, deviceId, name));

    /// <summary>Copie une image choisie (PNG, JPEG, SVG) dans <c>schemas/images/</c> du coffre (37C) ; rend son nom.</summary>
    /// <param name="path">Le fichier, hors du coffre.</param>
    public Outcome<string> AddImageFile(string path) => host.Use(vault => vault.AddSchemaImage(Path.GetFileName(path), vault.ReadImageToAdd(path)));

    /// <summary>Range une image déjà en main (tirée d'un fichier Visio) dans <c>schemas/images/</c> ; rend son nom.</summary>
    /// <param name="wanted">Le nom voulu ; l'extension vient du contenu.</param>
    /// <param name="bytes">Ses octets.</param>
    public Outcome<string> AddImage(string wanted, byte[] bytes) => host.Use(vault => vault.AddSchemaImage(wanted, bytes));

    /// <summary>Une image d'un schéma : son type MIME et ses octets.</summary>
    public Outcome<(string Type, byte[] Bytes)> ReadImage(string name) => host.Use(vault => vault.ReadSchemaImage(name));

    /// <summary>Lit un fichier Visio choisi pour l'import (37B) : rien n'est écrit dans le coffre.</summary>
    public Outcome<byte[]> ReadVisio(string path) => host.Use(vault => vault.ReadVisioToImport(path));
}
