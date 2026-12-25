entity d is
  generic (n : natural := 10);
end entity;
architecture a of d is
  signal s : bit := '0';
begin
  more : if n > 0 generate
    u : entity work.d generic map (n => n - 1);
  end generate;
end architecture;
entity tbd is end entity;
architecture a of tbd is
begin
  top : entity work.d generic map (n => 10);
end architecture;
