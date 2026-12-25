entity e9 is end entity;
architecture a of e9 is
  signal s9 : bit := '0';
begin
end architecture;

entity e8 is end entity;
architecture a of e8 is
  signal s8 : bit := '0';
begin
  u8 : entity work.e9;
end architecture;

entity e7 is end entity;
architecture a of e7 is
  signal s7 : bit := '0';
begin
  u7 : entity work.e8;
end architecture;

entity e6 is end entity;
architecture a of e6 is
  signal s6 : bit := '0';
begin
  u6 : entity work.e7;
end architecture;

entity e5 is end entity;
architecture a of e5 is
  signal s5 : bit := '0';
begin
  u5 : entity work.e6;
end architecture;

entity e4 is end entity;
architecture a of e4 is
  signal s4 : bit := '0';
begin
  u4 : entity work.e5;
end architecture;

entity e3 is end entity;
architecture a of e3 is
  signal s3 : bit := '0';
begin
  u3 : entity work.e4;
end architecture;

entity e2 is end entity;
architecture a of e2 is
  signal s2 : bit := '0';
begin
  u2 : entity work.e3;
end architecture;

entity e1 is end entity;
architecture a of e1 is
  signal s1 : bit := '0';
begin
  u1 : entity work.e2;
end architecture;

entity e0 is end entity;
architecture a of e0 is
  signal s0 : bit := '0';
begin
  u0 : entity work.e1;
end architecture;

entity tbc is end entity;
architecture a of tbc is
begin
  top : entity work.e0;
end architecture;
