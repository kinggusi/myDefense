-- Empty MySQL 8 staging database only. IDs (including external subjects and
-- request IDs) compare exactly; receipt and shop JSON must not be TINYTEXT.
create table alien_specs (
    atk_speed float(53) not null,
    attack_range float(53),
    base_atk integer not null,
    base_mp integer not null,
    is_locked bit not null,
    evolution_target_id bigint,
    id bigint not null,
    description varchar(255),
    name varchar(255),
    grade enum ('EPIC','LEGEND','MYTHIC','NORMAL','UNIQUE'),
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table auth_challenges (
    consumed bit not null,
    expires_at datetime(6) not null,
    purpose varchar(8) not null,
    user_id bigint,
    provider varchar(16) not null,
    id varchar(36) not null,
    nonce varchar(43) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table auth_external_identities (
    id bigint not null auto_increment,
    user_id bigint not null,
    provider varchar(16) not null,
    issuer varchar(256) not null,
    subject varchar(256) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table auth_guest_credentials (
    user_id bigint not null,
    secret_hash varchar(64) not null,
    primary key (secret_hash)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table auth_refresh_sessions (
    consumed bit not null,
    revoked bit not null,
    expires_at datetime(6) not null,
    user_id bigint not null,
    family_id varchar(36) not null,
    token_hash varchar(64) not null,
    primary key (token_hash)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table auth_session_families (
    revoked bit not null,
    expires_at datetime(6) not null,
    user_id bigint not null,
    id varchar(36) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table battle_entry_reservations (
    heart_cost integer not null,
    created_at datetime(6) not null,
    id bigint not null auto_increment,
    player_one_user_id bigint not null,
    player_two_user_id bigint not null,
    updated_at datetime(6) not null,
    map_id varchar(32) not null,
    battle_session_id varchar(64) not null,
    refund_reason enum ('MATCHMAKING_FAILED','SERVER_ABORTED','SESSION_FAILED'),
    status enum ('CHARGED','COMPLETED','REFUNDED') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table battle_player_settlements (
    abandoned bit not null,
    boss_kills integer not null,
    eliminated bit not null,
    eliminated_wave integer,
    final_in_game_gold integer not null,
    in_game_gold_earned integer not null,
    in_game_gold_spent integer not null,
    initial_in_game_gold integer not null,
    kills integer not null,
    player_slot integer not null,
    support_kills integer not null,
    battle_settlement_id bigint not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table battle_reward_claims (
    diamond integer not null,
    gold integer not null,
    universal_piece integer not null,
    claimed_at datetime(6) not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    reward_type varchar(32) not null,
    battle_session_id varchar(64) not null,
    reward_key varchar(128) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table battle_settlements (
    final_wave integer not null,
    created_at datetime(6),
    finished_at datetime(6),
    id bigint not null auto_increment,
    started_at datetime(6),
    updated_at datetime(6),
    map_id varchar(64),
    balance_version varchar(255) not null,
    battle_session_id varchar(255) not null,
    content_hash varchar(255) not null,
    request_id varchar(255) not null,
    summary_hash varchar(255) not null,
    result enum ('ABORTED','DEFEAT','VICTORY') not null,
    session_source enum ('LOCAL_DEVELOPMENT','PRODUCTION','VALIDATION_FIXTURE'),
    status enum ('ACCEPTED','COMPLETED','REJECTED'),
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table clan_account_states (
    clan_id bigint,
    joined_at datetime(6),
    pending_clan_id bigint,
    rejoin_available_at datetime(6),
    user_id bigint not null,
    role enum ('DEPUTY','LEADER','MEMBER'),
    primary key (user_id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table clan_command_receipts (
    id bigint not null auto_increment,
    processed_at datetime(6) not null,
    user_id bigint not null,
    request_id binary(16) not null,
    operation varchar(32) not null,
    fingerprint varchar(64) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table clans (
    active bit not null,
    member_count integer not null,
    disbanded_at datetime(6),
    id bigint not null auto_increment,
    leader_id bigint not null,
    revision bigint not null,
    name varchar(80) not null,
    normalized_name varchar(100) not null,
    description varchar(500) not null,
    notice varchar(2000) not null,
    join_mode enum ('APPROVAL','OPEN') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table daily_content_progresses (
    entry_date date not null,
    highest_cleared_stage integer not null,
    remaining_entries integer not null,
    created_at datetime(6) not null,
    id bigint not null auto_increment,
    updated_at datetime(6) not null,
    user_id bigint not null,
    content_type enum ('CULTIVATION_ZONE','MUTATION_LAB') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table daily_content_runs (
    first_clear bit not null,
    reward_amount integer not null,
    stage integer not null,
    created_at datetime(6) not null,
    id bigint not null auto_increment,
    updated_at datetime(6) not null,
    user_id bigint not null,
    run_id varchar(36) not null,
    entry_request_id varchar(64) not null,
    result_request_id varchar(64),
    content_type enum ('CULTIVATION_ZONE','MUTATION_LAB') not null,
    operation enum ('ENTER','SWEEP') not null,
    refund_reason enum ('MATCHMAKING_FAILED','SERVER_ABORTED','SESSION_FAILED'),
    status enum ('CLEARED','ENTERED','FAILED','REFUNDED','SWEPT') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table gacha_purchase (
    created_at datetime(6) not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    purchase_request_id binary(16) not null,
    product_id varchar(255) not null,
    response_json longtext,
    status enum ('COMPLETED','FAILED','PROCESSING') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table game_settlements (
    account_gold_after integer not null,
    cleared_wave integer not null,
    reward_gold integer not null,
    finished_at datetime(6) not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    session_id varchar(36) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table local_developer_credentials (
    user_id bigint not null,
    username varchar(64) not null,
    password_hash varchar(100) not null,
    primary key (username)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table monster_specs (
    drop_gold integer not null,
    grade integer not null,
    hp integer not null,
    move_speed float(53) not null,
    id bigint not null auto_increment,
    name varchar(255),
    type enum ('ELITE','FINAL_BOSS','MISSION_BOSS','NORMAL','WAVE_BOSS'),
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table mythic_breeding_accelerations (
    applied_units integer not null,
    remaining_diamond integer not null,
    requested_units integer not null,
    spent_diamond integer not null,
    breeding_slot_id bigint not null,
    created_at datetime(6) not null,
    id bigint not null auto_increment,
    ready_at_after datetime(6) not null,
    user_id bigint not null,
    response_status varchar(32) not null,
    request_id varchar(100) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table mythic_breeding_parents (
    breeding_slot_id bigint not null,
    id bigint not null auto_increment,
    user_alien_id bigint not null,
    parent_order enum ('A','B') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table mythic_breeding_requests (
    slot_no integer not null,
    created_at datetime(6) not null,
    id bigint not null auto_increment,
    response_claimed_at datetime(6),
    response_ready_at datetime(6),
    response_result_alien_id bigint,
    response_started_at datetime(6),
    user_id bigint not null,
    response_unlock_source varchar(16),
    response_status varchar(32) not null,
    request_id varchar(100) not null,
    payload_key varchar(200) not null,
    operation enum ('CLAIM','START','UNLOCK') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table mythic_breeding_slots (
    slot_no integer not null,
    claimed_at datetime(6),
    id bigint not null auto_increment,
    last_claimed_alien_id bigint,
    ready_at datetime(6),
    result_alien_id bigint,
    started_at datetime(6),
    user_id bigint not null,
    version bigint not null,
    claim_request_id varchar(255),
    start_request_id varchar(255),
    unlock_request_id varchar(255),
    status enum ('AVAILABLE','BREEDING','LOCKED','REWARD_READY') not null,
    unlock_source enum ('DEFAULT','GEM','LEVEL'),
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table quest_cycle_progresses (
    id bigint not null auto_increment,
    progress bigint not null,
    user_id bigint not null,
    cycle_key varchar(16) not null,
    quest_id varchar(64) not null,
    cycle_type enum ('DAILY','WEEKLY') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table quest_progresses (
    id bigint not null auto_increment,
    progress bigint not null,
    user_id bigint not null,
    quest_condition_id varchar(128) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table quest_reward_claims (
    reward_diamond integer not null,
    reward_gold integer not null,
    reward_universal_piece integer not null,
    claimed_at datetime(6) not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    request_id varchar(64) not null,
    reward_key varchar(128) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table quest_settlement_applications (
    applied_amount bigint not null,
    applied_at datetime(6) not null,
    battle_settlement_id bigint not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    quest_condition_id varchar(128) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table shop_ad_challenge (
    consumed bit not null,
    development bit not null,
    verified bit not null,
    expires_at datetime(6) not null,
    id bigint not null auto_increment,
    user_id bigint not null,
    challenge_id binary(16) not null,
    request_id binary(16) not null,
    day_key varchar(255) not null,
    provider_transaction_id varchar(255),
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table shop_receipt (
    id bigint not null auto_increment,
    user_id bigint not null,
    request_id binary(16) not null,
    operation varchar(255) not null,
    fingerprint longtext not null,
    response_json longtext not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table shop_state (
    id bigint not null auto_increment,
    user_id bigint not null,
    state_json longtext not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table tutorial_progress (
    completed_at datetime(6),
    revision bigint not null,
    reward_granted_at datetime(6),
    user_id bigint not null,
    practice_run_id binary(16),
    step enum ('BREEDING_GUIDE','COLLECTION_GUIDE','COMPLETED','NOT_STARTED','PRACTICE_PENDING','REWARD_READY','UPGRADE_GUIDE') not null,
    primary key (user_id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table tutorial_receipt (
    id bigint not null auto_increment,
    user_id bigint not null,
    request_id binary(16) not null,
    fingerprint varchar(256) not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table user_aliens (
    level integer not null,
    pieces integer not null,
    alien_id bigint,
    id bigint not null auto_increment,
    user_id bigint,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table user_planet_unlocks (
    id bigint not null auto_increment,
    unlocked_at datetime(6) not null,
    user_id bigint not null,
    map_id varchar(32) not null,
    source_battle_session_id varchar(64),
    unlock_source enum ('DEFAULT','PREVIOUS_PLANET_CLEAR') not null,
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

create table users (
    account_level integer not null,
    diamond integer not null,
    gold integer not null,
    growth_cell integer not null,
    heart integer not null,
    mutation_catalyst integer not null,
    universal_piece integer not null,
    id bigint not null auto_increment,
    last_heart_update_time datetime(6),
    password varchar(255),
    username varchar(255),
    primary key (id)
) engine=InnoDB default charset=utf8mb4 collate=utf8mb4_0900_bin;

alter table auth_external_identities
   add constraint uk_auth_external_identity unique (provider, issuer, subject);

alter table auth_guest_credentials
   add constraint UKs9rkei28i19wg91bwdy7jgcmn unique (user_id);

create index ix_auth_refresh_family
   on auth_refresh_sessions (family_id);

alter table battle_entry_reservations
   add constraint uk_battle_entry_reservation_session unique (battle_session_id);

alter table battle_player_settlements
   add constraint uk_battle_player_user unique (battle_settlement_id, user_id);

alter table battle_player_settlements
   add constraint uk_battle_player_slot unique (battle_settlement_id, player_slot);

alter table battle_reward_claims
   add constraint uk_battle_reward_user_key unique (user_id, reward_key);

alter table battle_settlements
   add constraint uk_battle_session unique (battle_session_id);

alter table battle_settlements
   add constraint uk_battle_request unique (request_id);

create index ix_clan_members
   on clan_account_states (clan_id);

create index ix_clan_applicants
   on clan_account_states (pending_clan_id);

alter table clan_command_receipts
   add constraint uk_clan_request unique (user_id, request_id);

alter table clans
   add constraint uk_clan_name unique (normalized_name);

alter table daily_content_progresses
   add constraint uk_daily_content_progress_user_type unique (user_id, content_type);

alter table daily_content_runs
   add constraint uk_daily_content_run_user_entry_request unique (user_id, entry_request_id);

alter table daily_content_runs
   add constraint UKj8dw6d4fwyy9ooc1ay5hstug unique (run_id);

alter table gacha_purchase
   add constraint uk_gacha_purchase_user_request unique (user_id, purchase_request_id);

alter table game_settlements
   add constraint UK2o29oxod612bsbgbntxycbw5v unique (session_id);

alter table local_developer_credentials
   add constraint UKqf48t2kmhdevd2jsxbn717kbj unique (user_id);

alter table mythic_breeding_accelerations
   add constraint uk_breeding_acceleration_user_request unique (user_id, request_id);

alter table mythic_breeding_parents
   add constraint uk_breeding_parent_user_alien unique (user_alien_id);

alter table mythic_breeding_parents
   add constraint uk_breeding_parent_slot_order unique (breeding_slot_id, parent_order);

alter table mythic_breeding_requests
   add constraint uk_breeding_request_user_request unique (user_id, request_id);

alter table mythic_breeding_slots
   add constraint uk_breeding_user_slot unique (user_id, slot_no);

alter table quest_cycle_progresses
   add constraint uk_quest_cycle_progress_user_quest_cycle unique (user_id, quest_id, cycle_key);

alter table quest_progresses
   add constraint uk_quest_progress_user_condition unique (user_id, quest_condition_id);

alter table quest_reward_claims
   add constraint uk_quest_reward_claim_user_reward unique (user_id, reward_key);

alter table quest_reward_claims
   add constraint uk_quest_reward_claim_user_request unique (user_id, request_id);

alter table quest_settlement_applications
   add constraint uk_quest_settlement_user_condition unique (battle_settlement_id, user_id, quest_condition_id);

alter table shop_ad_challenge
   add constraint UKel1qtncl76roi50cp0c90kky4 unique (user_id, request_id);

alter table shop_ad_challenge
   add constraint UKlpcawdkkte746aawdgwtjocx8 unique (provider_transaction_id);

alter table shop_ad_challenge
   add constraint UKjqi35q5a222nadgu2dme6laos unique (challenge_id);

alter table shop_receipt
   add constraint UKl4f1vudt2pd4ynmtqj27poslw unique (user_id, request_id);

alter table shop_state
   add constraint UKpqa1m8daof6c8ax21hql0a5v unique (user_id);

alter table tutorial_receipt
   add constraint UKp4ax7gc9p2pxl3ynqlk287u46 unique (user_id, request_id);

alter table user_aliens
   add constraint uk_user_alien_user_spec unique (user_id, alien_id);

alter table user_planet_unlocks
   add constraint uk_user_planet_unlock_user_map unique (user_id, map_id);

alter table auth_external_identities
   add constraint FK1yswrf8tmtqdg11fujo51om6e
   foreign key (user_id)
   references users (id);

alter table auth_guest_credentials
   add constraint FKd7ydvpawqp2gr18u9mpnny5je
   foreign key (user_id)
   references users (id);

alter table auth_refresh_sessions
   add constraint FKjl9ef17f2yf2snk9uc5kfs9tn
   foreign key (user_id)
   references users (id);

alter table auth_session_families
   add constraint FKcsegwpxuu94t8n5nrs90qf28j
   foreign key (user_id)
   references users (id);

alter table battle_entry_reservations
   add constraint FKmtqpolkamsn1tr6fdidk8con4
   foreign key (player_one_user_id)
   references users (id)
   on delete cascade;

alter table battle_entry_reservations
   add constraint FKdac19rdyotuv5opgxgnpw1k8i
   foreign key (player_two_user_id)
   references users (id)
   on delete cascade;

alter table battle_player_settlements
   add constraint FKcnv61wffdl2havh6rhmbd5yfa
   foreign key (battle_settlement_id)
   references battle_settlements (id);

alter table battle_player_settlements
   add constraint FKfx9676cik6v6oaftrjliafg03
   foreign key (user_id)
   references users (id);

alter table battle_reward_claims
   add constraint FKo2r4oiguxgxgyvgxtcabso9qk
   foreign key (user_id)
   references users (id);

alter table daily_content_progresses
   add constraint FK16drma1sr0o1swavtq74opbbr
   foreign key (user_id)
   references users (id)
   on delete cascade;

alter table daily_content_runs
   add constraint FKdbaprpfwygaynsparj8g01j29
   foreign key (user_id)
   references users (id)
   on delete cascade;

alter table gacha_purchase
   add constraint FKp7absgsgd5m5bax9u4tnq4p5j
   foreign key (user_id)
   references users (id);

alter table local_developer_credentials
   add constraint FKow4tqx2bc6838un3etasa5m7t
   foreign key (user_id)
   references users (id);

alter table mythic_breeding_accelerations
   add constraint FK3go4dde3g9x096aqnhcxvip03
   foreign key (breeding_slot_id)
   references mythic_breeding_slots (id);

alter table mythic_breeding_accelerations
   add constraint FKty1jy6h8wqul2xyfjxffrm6x
   foreign key (user_id)
   references users (id);

alter table mythic_breeding_parents
   add constraint FK4rsxm65d13fdk65iyivuyjsmx
   foreign key (breeding_slot_id)
   references mythic_breeding_slots (id);

alter table mythic_breeding_parents
   add constraint FKbv3uwtxm1ghw6hm96f12n65sm
   foreign key (user_alien_id)
   references user_aliens (id);

alter table mythic_breeding_requests
   add constraint FKm7wih7vyad40qesicpsrxwutu
   foreign key (user_id)
   references users (id);

alter table mythic_breeding_slots
   add constraint FKoxdk3wbu75ecxkhjmjh587iku
   foreign key (user_id)
   references users (id);

alter table quest_cycle_progresses
   add constraint FK3ho8i82946jfcfl7rnc80oluj
   foreign key (user_id)
   references users (id);

alter table quest_progresses
   add constraint FK3j8ql8qtdkfog4wcgmjhdd0oa
   foreign key (user_id)
   references users (id);

alter table quest_reward_claims
   add constraint FKsjpsyoic4qqbyvk0jwp1f73tq
   foreign key (user_id)
   references users (id);

alter table quest_settlement_applications
   add constraint FK2vo5r5u3ua1q27sg8efpotup2
   foreign key (battle_settlement_id)
   references battle_settlements (id);

alter table quest_settlement_applications
   add constraint FKn2hq5hpouj3jahn6rjhw2jx8f
   foreign key (user_id)
   references users (id);

alter table user_aliens
   add constraint FKqgxgq4l4a1ekvfjnywqh707dx
   foreign key (alien_id)
   references alien_specs (id);

alter table user_aliens
   add constraint FKokev0ccioqfxx66m4ssl1p6dx
   foreign key (user_id)
   references users (id);

alter table user_planet_unlocks
   add constraint FK7df9k9ju95m8s4ceorxduj2pj
   foreign key (user_id)
   references users (id)
   on delete cascade;
