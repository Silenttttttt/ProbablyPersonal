using Random = System.Random;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Text;

// Debug channel: create stock for testing trades (test saves only).
public static class DebugItems
{
    private static readonly string[] Candidates = { "100ml_cylinder","1ml_dropper","25ml_cylinder","50ml_cylinder","5ml_dropper","advanced_flux_agent","aquascan","armor_lining","aug_chip","aug_id_guide","aug_scanner","back_inv_save_bag","backpack_large","backpack_large_military","backpack_medium","backpack_medium_military","backpack_small","bandage_item","beis_icecream","birth_control_pill","black_injector","black_lamp","blank_keycard","blood_bag","blue_blood_bag","bottled_water","bottled_water_premium","bottle_hot_sauce","box_cutter","box_tampon","business_permit","c4","c4_set","caffeine_pill","canister_mbs","card_brewer","card_chem","card_mining","card_pharma","card_rev","cassette1","cassette10","cassette10d","cassette10l","cassette11","cassette11d","cassette11l","cassette12","cassette12d","cassette12l","cassette13","cassette13d","cassette13l","cassette14","cassette14d","cassette14l","cassette1d","cassette1l","cassette2","cassette2d","cassette2l","cassette3","cassette3d","cassette3l","cassette4","cassette4d","cassette4l","cassette5","cassette5d","cassette5l","cassette6","cassette6d","cassette6l","cassette7","cassette7d","cassette7l","cassette8","cassette8d","cassette8l","cassette9","cassette9d","cassette9l","cat_bar","cert1","cert2","cert3","cert4","chemistry_guide","chem_scanner","cigarette_color","cigarette_guide","cmd_keycard","combat_knife","combat_machete","common_chemical","common_electronic","common_medical","common_ore","crowbar","cup_noodle","current_converter","debris_pile1","debris_pile2","debris_pile3","deed","dossier","drain","dream_dust","empty_beer_bottle","energy_credit","energy_credit_breeder","energy_credit_dis","energy_credit_ext","energy_credit_hyp","energy_drink","eng_box","eng_keycard","evidence_box","exchange_directive","expedition_log","fanny_pack","fanta_pill","fat_meat","faucet","flashbang_grenade","flashlight","flux_agent","food_stamp","fuel_guide","galaxy_blend","gamblers_coin","gene_scanner","glass_shard","glass_shard_shiv","gun_part","hand","hand_guide","handnote","hatchet","hemostatic_bandage_item","hidden_save_bag","hydroponic_guide","hydroreed_filter","hypertech_electronic","ingot_book","injector_guide","intel_sec","joe_card","junk","kids_backpack","kids_backpack_large","kitchen_cleaver","kitchen_knife","kotton_fabric","large_bottled_water","large_purple_injector","li_eat_snackbar","liquid_luck","logo_checker","lottery_info","lottery_ticket","lottery_ticket_old","lou_bomb","lou_locker","lou_old_orders","luxury_supply_crate","meat_scrap","med_bottle_blue","med_bottle_orange","med_bottle_red","med_bottle_small_pink","med_bottle_violet","med_box","med_keycard","mentor_contract","metal_ingot","metal_scanner","mini_bottle","morsel","neuroactive_perfume","newspaper","nightmare_dust","nuclear_waste","nudka","nutrient_tablet","nutrient_tablet_container","nutrifruit_seed_packet","nuts_metal","pack_condom","packet_red_cigarette","paper_towel","permit_gun_1","permit_gun_2","permit_gun_3","phagimycin_pill","pheromone_perfume","pink_alt_injector","pink_injector","pipe_weapon","plasma_fuel","plastic_bag","portable_water_purifier","postit","printer_plastic","processed_cheese","processed_juice","processed_meat","processed_milk","procurement_slip","pure_white_injector","rare_electronic","rare_ore","raw_meat","red_beer","republic_transmitter","restricted_chemical","restricted_medical","rev_codeword","ribwich","ribwich_guide","rubbing_alcohol","salve","satchel","save_bag","scav_token","sci_keycard","scrap_metal","scratcher","scratcher_stack","sec_box","sec_keycard","sec_slip","self_refilling_neuroactive_perfume","ser_keycard","service_box","shampoo","showcase_save_bag","skincare_cream","skinning_knife","slip","small_bottled_water","small_morsel","small_raw_meat","smelling_salt","smoke_grenade","soda_red","sold_save_bag","stamp_guide","stun_baton","sup_keycard","surgery_tool","toilet_paper","toothpaste","topical_bandage_item","trashcan","tutorial_book","tutorial_page","unlicensed_phagimycin_pill","uv_filter","wanted_paper","water_filter","water_filter_adv","water_guide","water_jug","water_pitcher","water_ration","water_ration_small","water_tablet","water_tablet_container","water_tank","water_test_container","water_test_strip","wine_book","wire","zerochew","zyanide_pill" };

    public static GameItem Give(string id)
    {
        GameItem item = ModHelper.SpawnItem(id);
        if (item == null)
        {
            return null;
        }

        GeneralHelper.SetItemOwned(item, true);
        // A full inventory refuses it silently: the back storage, then.
        if (GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, item) <= 0)
        {
            if (GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, item) <= 0)
            {
                PlayerStore.Instance.AddDirectSellingItemToTable(item, isOwend: true);
            }
        }

        return item;
    }

    public static string Spawn(string list)
    {
        StringBuilder sb = new StringBuilder();
        foreach (string raw in list.Split(','))
        {
            string id = raw.Trim();
            GameItem item = id.Length > 0 ? Give(id) : null;
            sb.AppendLine(item != null ? "spawned " + item.GetDisplayName() + " [" + id + "] value " + (int)item.GetNegociatedValue() + (string.IsNullOrEmpty(item.shortDescription) ? "" : " | " + item.shortDescription) : "no item '" + id + "'");
        }

        return sb.ToString();
    }

    // Find up to n items the customer at the counter would buy and stock them.
    public static string SpawnWanted(int n)
    {
        PlayerStore s = PlayerStore.Instance;
        StoreClient c = s.currentClientInstance != null ? s.currentClientInstance.GetClientBlueprint() : null;
        if (c == null)
        {
            return "nobody at the counter";
        }

        List<string> order = new List<string>();
        if (c.clientBuyingIdList != null)
        {
            order.AddRange(c.clientBuyingIdList);
        }

        List<string> rest = new List<string>(Candidates);
        Random rng = ModRandom.New();
        for (int i = rest.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            string t = rest[i];
            rest[i] = rest[j];
            rest[j] = t;
        }

        order.AddRange(rest);
        StringBuilder sb = new StringBuilder();
        int found = 0;
        int tried = 0;
        foreach (string id in order)
        {
            if (found >= n || tried > 150)
            {
                break;
            }

            tried++;
            GameItem item;
            try
            {
                item = ModHelper.SpawnItem(id);
            }
            catch (Exception)
            {
                continue;
            }

            if (item == null)
            {
                continue;
            }

            GeneralHelper.SetItemOwned(item, true);
            bool wants = false;
            try
            {
                wants = c.IsClientBuyingThisItem(item);
            }
            catch (Exception)
            {
            }

            if (!wants)
            {
                item.Destroy();
                continue;
            }

            ModHelper.MoveItemToBackCounter(item);
            if (EmporiumEntry.Instance.GetBackInvItems().Contains(item))
            {
                PlayerStore.Instance.AddedItemToClientArea(item);
            }
            else
            {
                ModHelper.MoveItemToInventory(item);
            }

            found++;
            sb.AppendLine("spawned " + item.GetDisplayName() + " [" + id + "] value " + (int)item.GetNegociatedValue());
        }

        return sb.Length == 0 ? "found nothing they want in " + tried + " tries" : sb.ToString();
    }
}

// Debug: save sprites as PNGs in the mod data folder (dumpsprite <key> [key...]).
public static class DebugSprites
{
    // The plain face behind every aug portrait the mod carries, saved as base_<name>.png.
    public static string DumpAugBases()
    {
        int n = 0;
        foreach (KeyValuePair<string, Sprite> kv in new List<KeyValuePair<string, Sprite>>(SpriteDict.Instance.spriteDictionary))
        {
            if (kv.Value == null) continue;
            // Every portrait-sized sprite, so each aug can be matched to its real face.
            if ((int)kv.Value.textureRect.width != 288 || (int)kv.Value.textureRect.height != 211) continue;
            string name = kv.Value.name;
            Save(kv.Value, "base_" + name + "__" + kv.Key + ".png");
            n++;
        }

        return n + " of " + Faces.AugPng.Count + " bases saved";
    }

    private static void Save(Sprite s, string file)
    {
        Rect r = s.textureRect;
        RenderTexture rt = RenderTexture.GetTemporary(s.texture.width, s.texture.height);
        Graphics.Blit(s.texture, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
        // Texture and render-target coordinates both start at the bottom left.
        tex.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        ModHelper.WriteModDataFileBytes(DebugChannel.ModId, file, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
    }

    // itemart <id>: save an item's picture and report its size.
    public static string ItemArt(string id)
    {
        GameItem item = DirectoryMaster.Create<GameItem>(id);
        if (item == null) return "no item " + id;
        Sprite s = RenderHandler.LoadFromAtlas(item.spriteAtlasPath, item.spritePath);
        string info = item.spriteAtlasPath + "/" + item.spritePath + " rect " + s.textureRect + " unknown " + (s == RenderHandler.unknownSprite);
        Save(s, "item_" + id + ".png");
        item.Destroy();
        return info;
    }

    public static string Dump(string keys)
    {
        List<string> done = new List<string>();
        foreach (string key in keys.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            Sprite s;
            if (SpriteDict.Instance == null || !SpriteDict.Instance.spriteDictionary.TryGetValue(key, out s) || s == null)
            {
                done.Add(key + ": missing");
                continue;
            }

            Save(s, "sprite_" + key + ".png");
            done.Add(key + ": ok");
        }

        return string.Join(", ", done.ToArray());
    }
}
