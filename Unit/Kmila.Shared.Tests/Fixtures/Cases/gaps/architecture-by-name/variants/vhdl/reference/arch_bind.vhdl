-- v3.2.7 L7 (own design, MIT): an entity with two architectures. An instance that names one gets that one, also when
-- it is not the last analysed; an instance that names none gets the last analysed (LRM 7.3.3, default binding).
entity op is
  port (a, b : in bit; y : out bit);
end entity;
architecture and_arch of op is
begin
  y <= a and b;
end architecture;
architecture or_arch of op is
begin
  y <= a or b;
end architecture;

entity arch_bind is
end entity;
architecture sim of arch_bind is
  signal a, b, y_and, y_or, y_default : bit;
begin
  u_and     : entity work.op(and_arch) port map (a => a, b => b, y => y_and);
  u_or      : entity work.op(or_arch)  port map (a => a, b => b, y => y_or);
  u_default : entity work.op           port map (a => a, b => b, y => y_default);
  process
  begin
    a <= '0'; b <= '0'; wait for 1 ns;
    a <= '1'; b <= '0'; wait for 1 ns;
    a <= '0'; b <= '1'; wait for 1 ns;
    a <= '1'; b <= '1'; wait for 1 ns;
    wait;
  end process;
end architecture;
